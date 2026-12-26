using System.Diagnostics;
using OpenTelemetry;

namespace Meadowlark.Foundation.ServiceDefaults.Telemetry;

/// <summary>Provides a processor that hides <see cref="SecretPaths"/> in each span's name and tags.</summary>
internal sealed class SecretPathSpanProcessor : BaseProcessor<Activity>
{
    private readonly SecretPaths _paths;

    public SecretPathSpanProcessor(SecretPaths paths)
    {
        _paths = paths;
    }

    public override void OnEnd(Activity data)
    {
        data.DisplayName = _paths.Hide(data.DisplayName);

        // Copied, because setting a tag changes the list being read.
        foreach (var (name, value) in data.TagObjects.ToList())
        {
            var shown = _paths.HideIn(value);
            if (!ReferenceEquals(shown, value))
            {
                data.SetTag(name, shown);
            }
        }
    }
}
