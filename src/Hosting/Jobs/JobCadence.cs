namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>How a <see cref="JobPass"/> times the next pass.</summary>
public enum JobCadence
{
    /// <summary>After a wait from the end of this pass.</summary>
    After,

    /// <summary>At a fixed interval from the start of this pass, whatever the pass took.</summary>
    Every,

    /// <summary>At once.</summary>
    Again,
}
