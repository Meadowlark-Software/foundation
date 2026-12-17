namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents the locations of a PE image's data directories and section table.</summary>
/// <param name="DataDirectories">The offset of the optional header's data directory array.</param>
/// <param name="SectionTable">The offset of the first section header.</param>
/// <param name="SectionCount">The number of section headers.</param>
internal readonly record struct PeImageHeaders(int DataDirectories, int SectionTable, int SectionCount);
