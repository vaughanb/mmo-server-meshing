// Server Meshing add-on — MeshObjectId: the add-on's own number for a Unity object, in place of GetInstanceID.
using NUnit.Framework;
using UnityEngine;

namespace MultiplayerARPG.MMO.Mesh.Tests
{
    public class MeshObjectIdTests
    {
        [Test]
        public void AnObjectKeepsItsNumber_TwoObjectsDiffer_AndNoObjectIsZero()
        {
            GameObject a = new GameObject("a"), b = new GameObject("b");
            try
            {
                int idA = MeshObjectId.Of(a), idB = MeshObjectId.Of(b);

                Assert.That(idA, Is.Not.EqualTo(0));
                Assert.That(idB, Is.Not.EqualTo(0));
                Assert.That(idA, Is.Not.EqualTo(idB));
                Assert.That(MeshObjectId.Of(a), Is.EqualTo(idA));
                Assert.That(MeshObjectId.Of(a.transform), Is.Not.EqualTo(idA), "a component is another object");
                Assert.That(MeshObjectId.Of(null), Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void ADestroyedObject_StillHasItsNumber()
        {
            // The tables keyed by it drop an entry some frames after its object is gone, and must find it to drop it
            GameObject gone = new GameObject("gone");
            int id = MeshObjectId.Of(gone);
            Object.DestroyImmediate(gone);

            Assert.That(gone == null, Is.True, "destroyed, by Unity's test");
            Assert.That(MeshObjectId.Of(gone), Is.EqualTo(id));
        }
    }
}
