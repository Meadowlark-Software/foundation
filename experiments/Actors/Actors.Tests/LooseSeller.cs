namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A seller that keeps no state, so it is asked again when its answer is lost.</summary>
internal sealed partial class LooseSeller : IActor<SellerMessage>
{
    private static async ValueTask<string> Handle(Sell sell)
    {
        await Task.Yield();
        return $"{sell.Item} loose";
    }
}
