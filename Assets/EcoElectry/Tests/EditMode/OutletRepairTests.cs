using EcoElectry.Application.Survival;
using NUnit.Framework;

namespace EcoElectry.Tests.EditMode
{
    public sealed class OutletRepairTests
    {
        [Test]
        public void RepairRequiresRemovingBothScrewsAndVerifyingBeforeClosing()
        {
            var repair = new OutletRepair();
            Assert.That(repair.TryTrim(0), Is.False);
            Assert.That(repair.TryTurnCoverScrew(1), Is.True);
            Assert.That(repair.TryTurnCoverScrew(1), Is.False);
            Assert.That(repair.CoverRemoved, Is.False);
            Assert.That(repair.TryTurnCoverScrew(0), Is.True);
            Assert.That(repair.CoverRemoved, Is.True);
            Assert.That(repair.TryTighten(0), Is.False);

            for (int end = 0; end < 2; end++) Assert.That(repair.TryTrim(end), Is.True);
            for (int end = 0; end < 2; end++) Assert.That(repair.TryJoin(end), Is.True);

            FuseMeter meter = repair.Cable.Meter;
            meter.SetMode(MeterMode.Continuity);
            meter.TryContact((MeterProbe)0, 0, 0);
            meter.TryContact((MeterProbe)1, 0, 1);
            Assert.That(meter.Display, Is.EqualTo(MeterDisplay.OpenCircuit));
            Assert.That(repair.TrySeatCover(), Is.False);

            for (int end = 0; end < 2; end++) Assert.That(repair.TryTighten(end), Is.True);
            meter.TryContact((MeterProbe)0, 0, 0);
            meter.TryContact((MeterProbe)1, 0, 0);
            Assert.That(repair.Measured, Is.False);
            meter.TryContact((MeterProbe)1, 0, 1);
            Assert.That(repair.Measured, Is.True);
            Assert.That(repair.Completed, Is.False);

            Assert.That(repair.TrySeatCover(), Is.True);
            Assert.That(meter.Display, Is.EqualTo(MeterDisplay.NoContact));
            Assert.That(repair.TryTurnCoverScrew(0), Is.True);
            Assert.That(repair.Completed, Is.False);
            Assert.That(repair.TryTurnCoverScrew(1), Is.True);
            Assert.That(repair.Completed, Is.True);
        }
    }
}
