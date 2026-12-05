namespace EcoElectry.Application.Survival
{
    public sealed class OutletRepair
    {
        private readonly bool[] coverScrews = { true, true };
        private readonly bool[] terminals = new bool[2];

        public OutletRepair()
        {
            Cable = new CableRepair(() => TerminalsTightened);
            Cable.Meter.ContinuityReached += () => Measured |= CoverRemoved && TerminalsTightened;
        }

        public CableRepair Cable { get; }
        public bool CoverRemoved { get; private set; }
        public bool Measured { get; private set; }
        public bool TerminalsTightened => terminals[0] && terminals[1];
        public bool Completed => Measured && !CoverRemoved && coverScrews[0] && coverScrews[1];
        public bool IsFastened(int screw) => coverScrews[screw];
        public bool IsTightened(int terminal) => terminals[terminal];

        public bool TryTurnCoverScrew(int screw)
        {
            if ((uint)screw >= coverScrews.Length || CoverRemoved || Completed) return false;
            if (coverScrews[screw] == Measured) return false;
            coverScrews[screw] = Measured;
            if (!Measured && !coverScrews[0] && !coverScrews[1]) CoverRemoved = true;
            return true;
        }

        public bool TryTrim(int end) => CoverRemoved && Cable.TryTrim(end);
        public bool TryJoin(int end) => CoverRemoved && Cable.TryJoin(end);

        public bool TryTighten(int terminal)
        {
            if (!CoverRemoved || !Cable.BridgeInstalled || (uint)terminal >= terminals.Length || terminals[terminal])
                return false;
            Cable.Meter.StoreProbes();
            terminals[terminal] = true;
            return true;
        }

        public bool TrySeatCover()
        {
            if (!CoverRemoved || !Measured) return false;
            Cable.Meter.StoreProbes();
            CoverRemoved = false;
            return true;
        }
    }
}
