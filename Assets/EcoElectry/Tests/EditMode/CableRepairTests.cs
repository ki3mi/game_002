using EcoElectry.Application.Survival;
using NUnit.Framework;

namespace EcoElectry.Tests.EditMode
{
    public sealed class CableRepairTests
    {
        [Test]
        public void BothEndsMustBeTrimmedBeforeTheNewCableCanBeAttached()
        {
            var repair = new CableRepair();
            Assert.That(repair.TryTrim(1), Is.True);
            Assert.That(repair.TryTrim(1), Is.False);
            Assert.That(repair.TryJoin(1), Is.False);
            Assert.That(repair.TryTrim(0), Is.True);

            Assert.That(repair.TryJoin(1), Is.True);
            Assert.That(repair.TryJoin(1), Is.False);
            Assert.That(repair.BridgeInstalled, Is.False);
            Assert.That(repair.TryJoin(0), Is.True);
            Assert.That(repair.BridgeInstalled, Is.True);
            Assert.That(repair.Verified, Is.False);
        }

        [Test]
        public void OnlyContinuityAcrossDifferentEndsOfTheInstalledCableConfirmsTheRepair()
        {
            var repair = new CableRepair();
            FuseMeter meter = repair.Meter;
            int confirmations = 0;
            meter.ContinuityReached += () => confirmations++;
            meter.SetMode(MeterMode.Continuity);
            meter.TryContact((MeterProbe)0, 0, 0);
            meter.TryContact((MeterProbe)1, 0, 1);
            Assert.That(meter.Display, Is.EqualTo(MeterDisplay.OpenCircuit));

            repair.TryTrim(0);
            repair.TryTrim(1);
            repair.TryJoin(0);
            repair.TryJoin(1);
            Assert.That(meter.Display, Is.EqualTo(MeterDisplay.NoContact));
            meter.SetMode(MeterMode.DirectVoltage);
            meter.TryContact((MeterProbe)0, 0, 0);
            meter.TryContact((MeterProbe)1, 0, 0);
            Assert.That(repair.Verified, Is.False);
            meter.SetMode(MeterMode.Continuity);
            Assert.That(meter.Display, Is.EqualTo(MeterDisplay.SameTerminal));
            Assert.That(confirmations, Is.Zero);

            meter.TryContact((MeterProbe)1, 0, 1);
            Assert.That(repair.Verified, Is.True);
            Assert.That(confirmations, Is.EqualTo(1));
        }
    }
}
