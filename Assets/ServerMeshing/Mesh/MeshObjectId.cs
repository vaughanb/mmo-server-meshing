// Server Meshing add-on — a number for a Unity object, for the tables which follow objects from frame to frame.
//
// Object.GetInstanceID was that number. Unity 6.4 marks it obsolete and 6.5 refuses to compile it; what replaces it
// (EntityId, GetEntityId) is not there before 6.3, and the kit runs on 6.0 to 7.0. So the add-on numbers the objects
// it follows itself: the first one asked about is 1, the next 2, and an object keeps its number for as long as its
// script instance lives, destroyed or not. The numbers mean nothing outside this process and are not Unity's.
using System.Runtime.CompilerServices;
using System.Threading;
using Unity.Scripting.LifecycleManagement;

namespace MultiplayerARPG.MMO.Mesh
{
    /// <summary>MeshObjectId gives a Unity object a number of its own for this process (see the top of this file).</summary>
    [NoAutoStaticsCleanup] // an object keeps its number while it lives, and assets live across Plays
    public static class MeshObjectId
    {
        private sealed class Number { public int value; }

        // Weak: an entry goes when its object is collected, so nothing is kept alive and nothing needs clearing
        private static readonly ConditionalWeakTable<object, Number> Numbers = new ConditionalWeakTable<object, Number>();
        private static int _last;

        /// <summary>The object's number: the same every time for one object, different for two; 0 for no object.</summary>
        public static int Of(UnityEngine.Object target)
        {
            // Not the Unity null test: a destroyed object still has the number it was given
            if (ReferenceEquals(target, null))
                return 0;
            return Numbers.GetValue(target, _ => new Number { value = Interlocked.Increment(ref _last) }).value;
        }
    }
}
