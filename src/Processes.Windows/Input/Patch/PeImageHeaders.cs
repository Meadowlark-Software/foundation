namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Where the things an RVA is resolved against sit in an image.</summary>
/// <param name="DataDirectories">The offset of the optional header's data directory array.</param>
/// <param name="SectionTable">The offset of the first section header.</param>
/// <param name="SectionCount">How many section headers there are.</param>
internal readonly record struct PeImageHeaders(int DataDirectories, int SectionTable, int SectionCount);
