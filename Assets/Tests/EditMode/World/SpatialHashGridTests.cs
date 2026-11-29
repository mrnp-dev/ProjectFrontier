using NUnit.Framework;
using ProjectFrontier.World;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectFrontier.World.Tests
{
    /// <summary>#22: the spatial hash grid and prewarmed pool used by combat (and later pets/raid).</summary>
    public class SpatialHashGridTests
    {
        private readonly int[] _buf = new int[32];

        [Test]
        public void Query_FindsOnlyEntriesInRadiusAndLayer()
        {
            var g = new SpatialHashGrid(2f, 8, 16);
            int a = g.Insert(new Vector2(0f, 0f), 1, 10);
            int b = g.Insert(new Vector2(1.5f, 0f), 1, 11);
            g.Insert(new Vector2(5f, 5f), 1, 12);
            g.Insert(new Vector2(0.5f, 0.5f), 2, 13);

            int n = g.Query(Vector2.zero, 2f, 1, _buf);
            Assert.AreEqual(2, n);
            CollectionAssert.AreEquivalent(new[] { a, b }, new[] { _buf[0], _buf[1] });
            Assert.AreEqual(3, g.Query(Vector2.zero, 2f, 1 | 2, _buf));
        }

        [Test]
        public void Query_CrossesCellBoundariesAndNegativeCoordinates()
        {
            var g = new SpatialHashGrid(1f, 8, 16);
            g.Insert(new Vector2(-0.9f, -0.9f), 1, 0);
            g.Insert(new Vector2(0.9f, 0.9f), 1, 1);
            g.Insert(new Vector2(-1.1f, 0.2f), 1, 2);
            Assert.AreEqual(3, g.Query(Vector2.zero, 1.4f, 1, _buf));
        }

        [Test]
        public void Move_And_Remove_UpdateQueries()
        {
            var g = new SpatialHashGrid(2f, 8, 16);
            int h = g.Insert(new Vector2(10f, 10f), 1, 7);
            Assert.AreEqual(0, g.Query(Vector2.zero, 1f, 1, _buf));
            g.Move(h, new Vector2(0.2f, 0f));
            Assert.AreEqual(1, g.Query(Vector2.zero, 1f, 1, _buf));
            Assert.AreEqual(7, g.GetPayload(_buf[0]));
            g.Remove(h);
            Assert.IsFalse(g.IsValid(h));
            Assert.AreEqual(0, g.Query(Vector2.zero, 1f, 1, _buf));
            Assert.AreEqual(0, g.Count);
        }

        [Test]
        public void QueryNearest_PicksClosestAndHonoursExclude()
        {
            var g = new SpatialHashGrid(2f, 8, 16);
            int far = g.Insert(new Vector2(2f, 0f), 1, 0);
            int near = g.Insert(new Vector2(0.5f, 0f), 1, 1);
            Assert.AreEqual(near, g.QueryNearest(Vector2.zero, 3f, 1));
            Assert.AreEqual(far, g.QueryNearest(Vector2.zero, 3f, 1, excludeHandle: near));
            Assert.AreEqual(-1, g.QueryNearest(Vector2.zero, 0.2f, 1));
        }

        [Test]
        public void Insert_GrowsPastCapacity_AndReusesFreedHandles()
        {
            var g = new SpatialHashGrid(2f, 2, 4);
            for (int i = 0; i < 10; i++) g.Insert(new Vector2(i, 0f), 1, i);
            Assert.AreEqual(10, g.Count);
            Assert.GreaterOrEqual(g.Capacity, 10);
            g.Remove(3);
            int again = g.Insert(new Vector2(3f, 0f), 1, 99);
            Assert.AreEqual(3, again);
        }

        [Test]
        public void Query_StopsWhenBufferIsFull()
        {
            var g = new SpatialHashGrid(2f, 16, 16);
            for (int i = 0; i < 10; i++) g.Insert(new Vector2(0.01f * i, 0f), 1, i);
            var small = new int[4];
            Assert.AreEqual(4, g.Query(Vector2.zero, 1f, 1, small));
        }

        [Test]
        public void Query_DoesNotAllocate_AfterWarmup()
        {
            var g = new SpatialHashGrid(2f, 64, 64);
            for (int i = 0; i < 40; i++) g.Insert(new Vector2(i % 8, i / 8), 1, i);
            g.Query(new Vector2(3f, 3f), 3f, 1, _buf);
            int[] buf = _buf;
            Assert.That(() =>
            {
                for (int i = 0; i < 200; i++)
                {
                    g.Query(new Vector2(3f, 3f), 3f, 1, buf);
                    g.Move(i % 40, new Vector2(i % 7, i % 5));
                    g.QueryNearest(new Vector2(1f, 1f), 4f, 1);
                }
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void PrewarmedPool_PrewarmsReusesAndCaps()
        {
            int created = 0, released = 0;
            var pool = new PrewarmedPool<object>(() => { created++; return new object(); }, null, _ => released++, prewarm: 3, maxSize: 4);
            Assert.AreEqual(3, created);
            Assert.AreEqual(3, released, "prewarmed items start in the released state");

            object a = pool.Get(), b = pool.Get(), c = pool.Get(), d = pool.Get();
            Assert.AreEqual(4, created);
            Assert.IsNull(pool.Get(), "never grows past MaxSize");
            Assert.AreEqual(4, pool.CountActive);

            pool.Release(a);
            pool.Release(a);   // double release is ignored
            Assert.AreEqual(1, pool.CountInactive);
            Assert.AreSame(a, pool.Get());
            Assert.IsNotNull(b); Assert.IsNotNull(c); Assert.IsNotNull(d);
        }
    }
}
