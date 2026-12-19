namespace Amenone.ArchitectureGuard.Analyzers.Tests
{
    internal static class VContainerStub
    {
        public const string Source = @"
namespace VContainer
{
    [System.AttributeUsage(System.AttributeTargets.Constructor | System.AttributeTargets.Method | System.AttributeTargets.Property | System.AttributeTargets.Field)]
    public sealed class InjectAttribute : System.Attribute {}
}

namespace VContainer.Unity
{
    public interface IInitializable { void Initialize(); }
    public interface IPostInitializable { void PostInitialize(); }
    public interface IStartable { void Start(); }
    public interface IPostStartable { void PostStart(); }
    public interface IAsyncStartable { System.Threading.Tasks.Task StartAsync(System.Threading.CancellationToken cancellation = default); }
    public interface IFixedTickable { void FixedTick(); }
    public interface IPostFixedTickable { void PostFixedTick(); }
    public interface ITickable { void Tick(); }
    public interface IPostTickable { void PostTick(); }
    public interface ILateTickable { void LateTick(); }
    public interface IPostLateTickable { void PostLateTick(); }
}
";
    }
}
