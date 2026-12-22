namespace Meadowlark.Foundation.Actors.Nats.Tests;

internal sealed partial class Tally : IActor<TallyMessage>
{
    private int _total;
    private bool _tried;

    private void Handle(Add add) => _total += add.Amount;

    private void Handle(AddOnSecondTry add)
    {
        if (!_tried)
        {
            _tried = true;
            throw new InvalidOperationException("The first try fails.");
        }

        _total += add.Amount;
    }

    private void Handle(GetTotal request) => request.ReplyTo.Reply(_total);
}
