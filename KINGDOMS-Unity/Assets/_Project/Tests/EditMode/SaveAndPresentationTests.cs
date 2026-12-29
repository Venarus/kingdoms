using System;
using System.IO;
using Kingdoms.Core;
using Kingdoms.Kingdom;
using Kingdoms.Presentation;
using Kingdoms.SaveSystem;
using NUnit.Framework;

namespace Kingdoms.Tests.EditMode
{
    public sealed class SaveTests
    {
        private static KingdomSimulation Busy(ulong seed)
        {
            KingdomSimulation simulation = TestWorld.Found(seed);
            foreach (string id in new[] { "wheat_farm", "mill", "bakery", "townhouse" })
            {
                TestWorld.Add(simulation.State, id, 20 + simulation.State.Buildings.Count * 10, 20);
            }
            simulation.Place("woodcutter", 0, 40);
            for (int i = 0; i < 24 * 6 + 5; i += 1) simulation.Step();
            return simulation;
        }

        [Test]
        public void SameSeedGivesTheSameKingdom()
        {
            CollectionAssert.AreEqual(KingdomSave.Write(Busy(3).State), KingdomSave.Write(Busy(3).State));
        }

        [Test]
        public void LoadedGameContinuesExactlyLikeTheOriginal()
        {
            KingdomSimulation original = Busy(11);
            byte[] save = KingdomSave.Write(original.State);
            KingdomState state = KingdomSave.Read(save, TestWorld.Catalog);
            CollectionAssert.AreEqual(save, KingdomSave.Write(state));
            var loaded = new KingdomSimulation(state, TestWorld.Catalog, new TestTerrain());
            original.RunDays(20);
            loaded.RunDays(20);
            CollectionAssert.AreEqual(KingdomSave.Write(original.State), KingdomSave.Write(loaded.State));
        }

        [Test]
        public void DamagedSavesAreRejected()
        {
            byte[] save = KingdomSave.Write(TestWorld.Found().State);
            save[save.Length / 2] ^= 1;
            Assert.Throws<InvalidDataException>(() => KingdomSave.Read(save, TestWorld.Catalog));
            Assert.Throws<InvalidDataException>(() => KingdomSave.Read(new byte[3], TestWorld.Catalog));
        }
    }

    public sealed class PresentationTests
    {
        [Test]
        public void CameraPansRelativeToItsYaw()
        {
            var rig = new RtsCameraRig(96);
            rig.JumpTo(0, 0, 90, 50);
            rig.Pan(0, 1, 0.1);
            rig.Update(10);
            Assert.AreEqual(4.25, rig.X, 1e-6);
            Assert.AreEqual(0, rig.Z, 1e-6);
            rig.JumpTo(0, 0, 0, 50);
            rig.Pan(1, 1, 0.1);
            rig.Update(10);
            Assert.AreEqual(4.25, Math.Sqrt(rig.X * rig.X + rig.Z * rig.Z), 1e-6);
        }

        [Test]
        public void CameraStaysInsideItsLimits()
        {
            var rig = new RtsCameraRig(96);
            rig.JumpTo(500, -500, 0, 5000);
            Assert.AreEqual(96, rig.X, 0);
            Assert.AreEqual(-96, rig.Z, 0);
            Assert.AreEqual(210, rig.Distance, 0);
            rig.Zoom(1000);
            rig.Update(10);
            Assert.AreEqual(16, rig.Distance, 1e-6);
            for (int i = 0; i < 100; i += 1) rig.Pan(-1, 0, 1);
            rig.Update(10);
            Assert.AreEqual(-96, rig.X, 1e-6);
        }

        [Test]
        public void SmoothingDoesNotDependOnFrameRate()
        {
            var slow = new RtsCameraRig(96);
            var fast = new RtsCameraRig(96);
            slow.Zoom(5);
            fast.Zoom(5);
            for (int i = 0; i < 15; i += 1) slow.Update(1 / 30.0);
            for (int i = 0; i < 60; i += 1) fast.Update(1 / 120.0);
            Assert.AreEqual(slow.Distance, fast.Distance, 1e-9);
        }

        [Test]
        public void CameraLooksAtItsTarget()
        {
            var rig = new RtsCameraRig(96);
            rig.JumpTo(12, -7, 30, 80);
            CameraPose pose = rig.GetPose(3);
            double yaw = pose.YawDegrees * Math.PI / 180;
            double pitch = pose.PitchDegrees * Math.PI / 180;
            Assert.AreEqual(12, pose.X + Math.Sin(yaw) * Math.Cos(pitch) * 80, 1e-9);
            Assert.AreEqual(5, pose.Y - Math.Sin(pitch) * 80, 1e-9);
            Assert.AreEqual(-7, pose.Z + Math.Cos(yaw) * Math.Cos(pitch) * 80, 1e-9);
            Assert.IsTrue(pose.PitchDegrees > RtsCameraRig.MinPitch && pose.PitchDegrees < RtsCameraRig.MaxPitch);
        }

        [Test]
        public void EdgeScrollReactsOnlyNearTheBorder()
        {
            Assert.AreEqual(-1, RtsCameraRig.EdgeScroll(3, 1920, 12));
            Assert.AreEqual(1, RtsCameraRig.EdgeScroll(1915, 1920, 12));
            Assert.AreEqual(0, RtsCameraRig.EdgeScroll(900, 1920, 12));
            Assert.AreEqual(0, RtsCameraRig.EdgeScroll(-40, 1920, 12));
        }

        [Test]
        public void SelectionReplacesTogglesAndForgets()
        {
            var selection = new SelectionModel();
            int changes = 0;
            selection.Changed += () => changes += 1;
            selection.Replace(new[] { 4, 9, 4 });
            CollectionAssert.AreEqual(new[] { 4, 9 }, selection.Ids);
            selection.Toggle(9);
            selection.Toggle(2);
            CollectionAssert.AreEqual(new[] { 4, 2 }, selection.Ids);
            selection.Forget(77);
            selection.Forget(4);
            Assert.AreEqual(4, changes);
            Assert.IsFalse(selection.Contains(4));
        }
    }
}
