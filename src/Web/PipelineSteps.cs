namespace Meadowlark.Foundation.Web;

/// <summary>Represents whether the app used any step of <see cref="WebPipelineExtensions"/>, on its pipeline or a branch.</summary>
internal sealed class PipelineSteps
{
    public bool Taken { get; private set; }

    public void Take() => Taken = true;
}
