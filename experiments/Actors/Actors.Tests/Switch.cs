namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Represents a switch that a node serves, and that is off again after a restart.</summary>
internal sealed partial class Switch : IActor<SwitchMessage>
{
    [NotSaved]
    private bool _isOn;

    private void Handle(Flip flip) => _isOn = !_isOn;

    private bool Handle(IsOn question) => _isOn;
}
