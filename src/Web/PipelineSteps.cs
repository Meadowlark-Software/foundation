namespace Meadowlark.Foundation.Web;

/// <summary>Whether the app took any step of <see cref="WebPipelineExtensions"/>, on its own pipeline or a branch of it.</summary>
internal sealed class PipelineSteps
{
    public bool Taken { get; private set; }

    public void Take() => Taken = true;
}
