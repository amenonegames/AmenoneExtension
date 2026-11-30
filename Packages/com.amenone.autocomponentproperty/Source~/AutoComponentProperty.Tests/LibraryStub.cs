using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Amenone.AutoComponentProperty.Tests
{
    internal sealed class LibraryStub
    {
        // Stands in for UnityEngine.dll: '==' treats a destroyed object as null, and every lookup is recorded.
        public static readonly LibraryStub UnityEngine = new LibraryStub("UnityEngine", @"
namespace UnityEngine
{
    public class Object
    {
        public bool IsDestroyed;

        public static bool operator ==(Object x, Object y) => IsNull(x) ? IsNull(y) : !IsNull(y) && ReferenceEquals(x, y);

        public static bool operator !=(Object x, Object y) => !(x == y);

        public override bool Equals(object other) => ReferenceEquals(this, other);

        public override int GetHashCode() => base.GetHashCode();

        private static bool IsNull(Object target) => ReferenceEquals(target, null) || target.IsDestroyed;
    }

    public class Component : Object
    {
        public readonly System.Collections.Generic.List<object> Attached = new System.Collections.Generic.List<object>();
        public readonly System.Collections.Generic.List<string> Lookups = new System.Collections.Generic.List<string>();

        public Transform transform => null;

        public GameObject gameObject => null;

        public T GetComponent<T>() => Find<T>(""GetComponent"");

        public T[] GetComponents<T>() => FindAll<T>(""GetComponents"");

        public T GetComponentInChildren<T>(bool includeInactive) => Find<T>(""GetComponentInChildren:"" + includeInactive);

        public T[] GetComponentsInChildren<T>(bool includeInactive) => FindAll<T>(""GetComponentsInChildren:"" + includeInactive);

        public T GetComponentInParent<T>(bool includeInactive) => Find<T>(""GetComponentInParent:"" + includeInactive);

        public T[] GetComponentsInParent<T>(bool includeInactive) => FindAll<T>(""GetComponentsInParent:"" + includeInactive);

        private T Find<T>(string lookup)
        {
            var all = FindAll<T>(lookup);
            return all.Length == 0 ? default : all[0];
        }

        private T[] FindAll<T>(string lookup)
        {
            Lookups.Add(lookup);
            var found = new System.Collections.Generic.List<T>();
            foreach (var item in Attached)
            {
                if (item is T match && !(item is Object { IsDestroyed: true }))
                {
                    found.Add(match);
                }
            }

            return found.ToArray();
        }
    }

    public class Behaviour : Component
    {
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public class Transform : Component
    {
    }

    public class Rigidbody : Component
    {
    }

    public sealed class GameObject : Object
    {
    }

    public sealed class SerializeField : System.Attribute
    {
    }
}");

        private readonly Lazy<byte[]> _image;

        public LibraryStub(string assemblyName, string source, params LibraryStub[] dependencies)
            : this(assemblyName, new Lazy<byte[]>(() => GeneratorRunner.EmitLibrary(assemblyName, source, dependencies)), dependencies)
        {
        }

        private LibraryStub(string assemblyName, Lazy<byte[]> image, IReadOnlyList<LibraryStub> dependencies)
        {
            AssemblyName = assemblyName;
            Dependencies = dependencies;
            _image = image;
        }

        public string AssemblyName { get; }

        public IReadOnlyList<LibraryStub> Dependencies { get; }

        public byte[] Image => _image.Value;

        public MetadataReference Reference => MetadataReference.CreateFromImage(Image);

        public static LibraryStub FromImage(string assemblyName, byte[] image) =>
            new LibraryStub(assemblyName, new Lazy<byte[]>(() => image), Array.Empty<LibraryStub>());

        public IEnumerable<LibraryStub> WithDependencies() => Dependencies.SelectMany(dependency => dependency.WithDependencies()).Append(this);
    }
}
