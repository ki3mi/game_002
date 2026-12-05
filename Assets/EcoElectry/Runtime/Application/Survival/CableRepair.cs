namespace EcoElectry.Application.Survival
{
    public sealed class CableRepair
    {
        private readonly bool[] trimmed = new bool[2];
        private readonly bool[] joined = new bool[2];

        public CableRepair() : this(() => true) { }

        internal CableRepair(System.Func<bool> canConduct) =>
            Meter = new FuseMeter(() => BridgeInstalled && canConduct());

        public FuseMeter Meter { get; }
        public bool BothTrimmed => trimmed[0] && trimmed[1];
        public bool BridgeInstalled => joined[0] && joined[1];
        public bool Verified => Meter.Display == MeterDisplay.Continuity;

        public bool IsTrimmed(int end) => trimmed[end];
        public bool IsJoined(int end) => joined[end];

        public bool TryTrim(int end)
        {
            if ((uint)end >= trimmed.Length || trimmed[end]) return false;
            Meter.StoreProbes();
            trimmed[end] = true;
            return true;
        }

        public bool TryJoin(int end)
        {
            if (!BothTrimmed || (uint)end >= joined.Length || joined[end]) return false;
            Meter.StoreProbes();
            joined[end] = true;
            return true;
        }
    }
}
