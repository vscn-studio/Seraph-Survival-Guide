#nullable enable
// Adapted from the local VS Insight hidden-context checks.
using SeraphSurvivalGuide;
using OpenTK.Graphics.OpenGL;
using OpenTK.Windowing.Desktop;
using Vintagestory.API.Client;
using System.Reflection;

// A hidden native GL context with a small stand-in for the client API.
// Exercise the same Stage code shipped in the mod, including its exception path.
public class RenderCheck : DispatchProxy
{
    Func<string, object?[], object?> invoke = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => invoke(method!.Name, args!);
    internal static T Mock<T>(Func<string, object?[], object?> invoke) where T : class
    {
        var mock = Create<T, RenderCheck>();
        ((RenderCheck)(object)mock).invoke = invoke;
        return mock;
    }

    static FrameBufferRef CreateBuffer(FramebufferAttrs spec)
    {
        var fb = new FrameBufferRef { FboId = GL.GenFramebuffer(), Width = spec.Width, Height = spec.Height };
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, fb.FboId);
        foreach (var a in spec.Attachments)
        {
            var t = a.Texture;
            int id = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, id);
            GL.TexImage2D(TextureTarget.Texture2D, 0, (PixelInternalFormat)t.PixelInternalFormat, t.Width, t.Height, 0, (PixelFormat)t.PixelFormat, PixelType.Float, IntPtr.Zero);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)t.MinFilter);
            GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, (FramebufferAttachment)a.AttachmentType, TextureTarget.Texture2D, id, 0);
            if (a.AttachmentType == EnumFramebufferAttachment.DepthAttachment) fb.DepthTextureId = id;
            else fb.ColorTextureIds = [id];
        }
        if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != FramebufferErrorCode.FramebufferComplete)
            throw new Exception("Incomplete framebuffer");
        return fb;
    }

    public static void Run(string game, Action<bool, string> check)
    {
        using var window = new NativeWindow(new NativeWindowSettings { StartVisible = false, StartFocused = false, ClientSize = new(128, 128) });
        Console.WriteLine("Hidden GL context: " + GL.GetString(StringName.Version));
        int program = GL.CreateProgram();
        void Attach(ShaderType type, string code)
        {
            int shader = GL.CreateShader(type);
            GL.ShaderSource(shader, code);
            GL.CompileShader(shader);
            GL.AttachShader(program, shader);
            GL.DeleteShader(shader);
        }
        Attach(ShaderType.VertexShader, """
            #version 330 core
            uniform mat4 projectionMatrix, modelViewMatrix, viewMatrix, modelMatrix;
            uniform int worldPass;
            uniform int composite;
            uniform float z;
            const vec2 corners[3]=vec2[](vec2(0,0),vec2(1,0),vec2(.5,1));
            void main(){
                if(composite==1)gl_Position=vec4(gl_VertexID==1?3:-1,gl_VertexID==2?3:-1,-z/150.,1);
                else if(worldPass==1) gl_Position=projectionMatrix*viewMatrix*modelMatrix*vec4(corners[gl_VertexID],.5,1);
                else gl_Position=projectionMatrix*modelViewMatrix*vec4(corners[gl_VertexID],.5,1);
            }
            """);
        Attach(ShaderType.FragmentShader, """
            #version 330 core
            out vec4 color;
            uniform float red;
            uniform int composite;
            uniform sampler2D tex;
            void main(){
                if(composite==1){
                    color=texelFetch(tex,ivec2(gl_FragCoord.xy),0);
                    if(color.a==0.)discard;
                } else color=vec4(red,1,0,1);
            }
            """);
        GL.LinkProgram(program);
        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int linked);
        check(linked == 1, GL.GetProgramInfoLog(program));
        GL.UseProgram(program);
        GL.BindVertexArray(GL.GenVertexArray());
        using var buffer = new Vintagestory.Client.NoObf.UBO { Handle = GL.GenBuffer(), Size = 16384 };
        buffer.Bind();
        GL.BufferData(BufferTarget.UniformBuffer, buffer.Size, IntPtr.Zero, BufferUsageHint.DynamicDraw);
        buffer.Unbind();
        var ubos = new Vintagestory.API.Datastructures.OrderedDictionary<string, UBORef> { { "Animation", buffer } };
        var shader = Mock<IShaderProgram>((name, args) =>
        {
            if (name == "get_UBOs") return ubos;
            if (name == "UniformMatrix") GL.UniformMatrix4(GL.GetUniformLocation(program, (string)args[0]!), 1, false, (float[])args[1]!);
            return null;
        });
        void Composite(float z)
        {
            GL.Disable(EnableCap.ScissorTest);
            GL.Enable(EnableCap.DepthTest);
            GL.DepthMask(true);
            GL.Viewport(0, 0, 128, 128);
            GL.ClearColor(0, 0, 1, 1);
            GL.ClearDepth((1 - 50d / 150) / 2);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            GL.Uniform1(GL.GetUniformLocation(program, "composite"), 1);
            var pixel = new byte[4];
            byte ReadRed(float layer)
            {
                GL.Uniform1(GL.GetUniformLocation(program, "z"), layer);
                GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
                GL.ReadPixels(70, 32, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
                return pixel[0];
            }
            check(ReadRed(35) == 0 && ReadRed(z) == 255, "Native inset occluded lesson");
            GL.ReadPixels(0, 0, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
            check(pixel[2] == 255, "Transparent area overwrote dialog");
            GL.Uniform1(GL.GetUniformLocation(program, "composite"), 0);
            GL.ClearDepth(1);
            GL.ClearColor(0, 0, 0, 0);
            GL.DepthMask(false);
            GL.Disable(EnableCap.DepthTest);
            GL.Enable(EnableCap.ScissorTest);
            GL.Viewport(3, 4, 91, 92);
        }
        bool fail = false;
        int reads = 0, draws = 0;
        var render = Mock<IRenderAPI>((name, args) =>
        {
            switch (name)
            {
                case "get_CurrentActiveShader": return shader;
                case "get_CurrentFrameBuffer": return null;
                case "set_CurrentFrameBuffer":
                    var fb = (FrameBufferRef?)args[0];
                    GL.BindFramebuffer(FramebufferTarget.Framebuffer, fb?.FboId ?? 0);
                    if (fb != null) GL.Viewport(0, 0, fb.Width, fb.Height);
                    break;
                case "CreateFrameBuffer": return CreateBuffer((FramebufferAttrs)args[0]!);
                case "DestroyFrameBuffer": GL.DeleteFramebuffer(((FrameBufferRef)args[0]!).FboId); break;
                case "GLDeleteTexture": GL.DeleteTexture((int)args[0]!); break;
                case "GLDepthMask": GL.DepthMask((bool)args[0]!); break;
                case "GLEnableDepthTest": GL.Enable(EnableCap.DepthTest); break;
                case "GLDisableDepthTest": GL.Disable(EnableCap.DepthTest); break;
                case "GlEnableCullFace": GL.Enable(EnableCap.CullFace); break;
                case "GlDisableCullFace": GL.Disable(EnableCap.CullFace); break;
                case "GlScissorFlag":
                    if ((bool)args[0]!) GL.Enable(EnableCap.ScissorTest); else GL.Disable(EnableCap.ScissorTest);
                    break;
                case "GlViewport": GL.Viewport((int)args[0]!, (int)args[1]!, (int)args[2]!, (int)args[3]!); break;
                case "get_CurrentModelviewMatrix":
                case "get_CurrentProjectionMatrix": return new float[16];
                case "RenderMultiTextureMesh":
                    if (fail) throw new InvalidDataException("Test draw failure");
                    GL.Uniform1(GL.GetUniformLocation(program, "worldPass"), args[1]?.ToString() is "tex" or "entityTex" ? 1:0);
                    draws++;
                    float red = ((MultiTextureMeshRef)args[0]!).textureids[0];
                    GL.Uniform1(GL.GetUniformLocation(program, "red"), red);
                    GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
                    break;
                case "Render2DTexture":
                    int width = (int)(float)args[3]!, height = (int)(float)args[4]!;
                    var pixels = new byte[width * height * 4];
                    GL.BindTexture(TextureTarget.Texture2D, (int)args[0]!);
                    GL.GetTexImage(TextureTarget.Texture2D, 0, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
                    check(pixels[(32 * width + 70) * 4] == 255 && pixels[3] == 0, "Projection, transparency or depth failed");
                    Composite((float)args[5]!);
                    reads++;
                    break;
                default: throw new NotImplementedException(name);
            }
            return null;
        });
        GL.Enable(EnableCap.CullFace);
        GL.Enable(EnableCap.ScissorTest);
        GL.Disable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Lequal);
        GL.DepthMask(false);
        GL.Viewport(3, 4, 91, 92);
        Vintagestory.API.Config.RuntimeEnv.GUIScale = 1;
        using var stage = new WorkshopViewport(render);
        for (int i = 0; i < 3; i++)
        {
            fail = i == 2;
            var bounds = ElementBounds.Fixed(0, 0, 128+i, 100);
            bounds.ParentBounds = ElementBounds.Empty;
            bounds.CalcWorldBounds();
            try
            {
                stage.Draw(bounds, sh =>
                {
                    foreach (int n in new int[] {1,0})
                    {
                        var mat = System.Numerics.Matrix4x4.CreateScale(1, 1, 1) *
                            System.Numerics.Matrix4x4.CreateTranslation(-.5f, -.7f, -n);
                        stage.Upload(sh, "modelViewMatrix", mat);
                        render.RenderMultiTextureMesh(new MultiTextureMeshRef([], [n]), "tex2d");
                    }
                });
            }
            catch (InvalidDataException) when (fail) { }
            int[] viewport = new int[4];
            GL.GetInteger(GetPName.Viewport, viewport);
            check(viewport.SequenceEqual(new[] { 3, 4, 91, 92 }) && GL.GetInteger(GetPName.FramebufferBinding) == 0, "Framebuffer/viewport leaked");
            check(!GL.IsEnabled(EnableCap.DepthTest) && GL.IsEnabled(EnableCap.CullFace) && GL.IsEnabled(EnableCap.ScissorTest)
                && !GL.GetBoolean(GetPName.DepthWritemask) && GL.GetInteger(GetPName.DepthFunc) == (int)DepthFunction.Lequal, "GL state leaked");
        }
        check(reads == 2 && draws == 4 && GL.GetError() == ErrorCode.NoError, "GL draw failed");
        Console.WriteLine("PASS  Depth, compositing, resize, GL state and exception recovery");
        fail = false;
        WindowCheck.Run(game, check, ((RenderCheck)(object)render).invoke);
    }
}
