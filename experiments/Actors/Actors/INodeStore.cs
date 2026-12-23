namespace Meadowlark.Foundation.Actors;

/// <summary>All that nodes share: the states of their actors, which of those have work to finish, and which nodes there are.</summary>
/// <remarks>They are one, as a node that kept states where it could not see that another took its place would be unsafe.</remarks>
public interface INodeStore : IActorStore, IWorkMarks, INodeClaims;
