namespace Meadowlark.Foundation.Actors;

/// <summary>Turns reply channels into addresses another process can reply to, and back.</summary>
internal interface IReplyDirectory
{
    string Export<TReply>(IReplyTo<TReply> reply, IWireValue<TReply> wire);

    IReplyTo<TReply> Import<TReply>(string address, IWireValue<TReply> wire);
}
