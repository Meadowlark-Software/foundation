namespace Meadowlark.Foundation.Actors;

/// <summary>What one actor holds of an ask, whatever its reply's type, so that the asker hears of a reply that will not come.</summary>
internal interface IReplyChannel
{
    /// <summary>Tells the asker there will be no reply, unless it was replied to or another actor now has the request.</summary>
    /// <param name="why"><see cref="WireAnswer.Failed"/> or <see cref="WireAnswer.Stopped"/>.</param>
    void Refuse(WireAnswer why);

    /// <summary>Tells the asker there will be no reply if the handler, now done, only tried to pass the request on, and was refused.</summary>
    void EndHandler();
}
