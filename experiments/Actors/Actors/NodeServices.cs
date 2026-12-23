namespace Meadowlark.Foundation.Actors;

/// <summary>What a node does for its actors.</summary>
/// <param name="Sends">Delivers what they save to send.</param>
/// <param name="Reminders">Gives them their reminders when due.</param>
/// <param name="Replies">Finds an ask made on any node.</param>
/// <param name="Marks">Where those with work to finish are marked, if the node has a store.</param>
/// <param name="CanPublish">Whether the node has a log for events.</param>
/// <param name="CountDropped">Counts a message lost with nobody told, by the reason.</param>
/// <param name="Follows">Follows other actors, on any node.</param>
internal sealed record NodeServices(INodeSends Sends, NodeReminders Reminders, NodeReplies Replies, IWorkMarks? Marks, bool CanPublish, Action<string> CountDropped, NodeFollows Follows);
