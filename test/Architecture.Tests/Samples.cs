using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Architecture.Tests;

/// <summary>Types for the reflection-based checks to inspect.</summary>
/// <remarks>Static because it only groups nested sample types.</remarks>
public static class Samples
{
    public interface IBehavior
    {
        void Act();
    }

    public sealed class RegisteredBehavior : IBehavior
    {
        public void Act()
        {
        }
    }

    public sealed class UnregisteredBehavior : IBehavior
    {
        public void Act()
        {
        }
    }

    public interface ISecondBehavior
    {
        void ActAgain();
    }

    public sealed class TwoPortBehavior : IBehavior, ISecondBehavior
    {
        public void Act()
        {
        }

        public void ActAgain()
        {
        }
    }

    public static IServiceCollection AddSampleServices(IServiceCollection services) =>
        services.AddSingleton<IBehavior, RegisteredBehavior>();
}
