using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.GameContent;

namespace SeraphSurvivalGuide;

// RKN and Toolsmith can directly exchange stacks without firing a vanilla crafting event.
internal sealed class InventoryStep : TutorialStepReceive
{
    private readonly System.Func<ItemStack, bool> matches;
    private readonly System.Func<ItemStack, bool> alreadyMade;
    private readonly System.Func<BlockSelection, bool> lookingAt;

    public InventoryStep(ICoreClientAPI api, string id, System.Func<ItemStack, bool> matches, int count = 1,
        System.Func<ItemStack, bool> alreadyMade = null, System.Func<BlockSelection, bool> lookingAt = null)
        : base(api, (api.ModLoader?.GetMod("seraphguidepackage") != null ? "seraphguidepackage:" : "seraphguide:") + id, _ => false, EnumReceiveType.Collect, count)
    {
        code = id;
        this.matches = matches;
        this.alreadyMade = alreadyMade;
        this.lookingAt = lookingAt;
    }

    public override bool OnItemStackReceived(ItemStack stack, string eventName) => false;

    public override bool OnBlockLookedAt(BlockSelection selection)
    {
        if (lookingAt?.Invoke(selection) != true) return false;
        Skip();
        return true;
    }

    public override bool DoCheckPlayerInventory(IPlayerInventoryManager manager)
    {
        int total = Count(manager.GetOwnInventory(GlobalConstants.hotBarInvClassName));
        if (total < watcher.QuantityGoal)
            total += Count(manager.GetOwnInventory(GlobalConstants.backpackInvClassName));

        total = Math.Min(total, watcher.QuantityGoal);
        if (total == watcher.QuantityAchieved) return false;
        watcher.QuantityAchieved = total;
        return true;
    }

    private int Count(IInventory inventory)
    {
        int total = 0;
        if (inventory == null) return total;
        for (int i = 0; i < inventory.Count; i++)
        {
            var stack = inventory[i]?.Itemstack;
            if (stack?.Collectible == null || stack.StackSize <= 0) continue;
            if (alreadyMade?.Invoke(stack) == true) return watcher.QuantityGoal;
            if (matches(stack)) total += stack.StackSize;
        }
        return total;
    }
}
