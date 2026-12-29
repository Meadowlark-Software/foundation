namespace Meadowlark.Foundation.Architecture;

/// <summary>Provides the files that git would commit.</summary>
internal interface ICommittableFiles
{
    /// <summary>Lists the tracked files and the new files that git does not ignore, as paths relative to the root.</summary>
    Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken);
}
