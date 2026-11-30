using System;

namespace MP1.Game
{
    public enum BossKind { CometWarden, Leviathan }
    public enum BossPhase { Passes, Nodes, Core, Support, Defeated }

    /// <summary>Pure phase rules for the two Meteor Defense bosses.</summary>
    public sealed class BossFight
    {
        public BossKind Kind { get; }
        public BossPhase Phase { get; private set; }
        public int PassesLeft { get; private set; }
        public int PassesHit { get; private set; }
        public int PassesMissed { get; private set; }
        public int NodesLeft { get; private set; }
        public int CoreWordsLeft { get; private set; }
        public double CoreClosedUntil { get; private set; }
        public bool Won { get; private set; }

        public BossFight(BossKind kind)
        {
            Kind = kind;
            Phase = kind == BossKind.CometWarden ? BossPhase.Passes : BossPhase.Nodes;
            PassesLeft = kind == BossKind.CometWarden ? 3 : 0;
            NodesLeft = kind == BossKind.Leviathan ? 3 : 0;
            CoreWordsLeft = kind == BossKind.Leviathan ? 3 : 0;
        }

        public float NextPassSeconds(float baseSeconds) => baseSeconds * (float)Math.Pow(1.1, PassesMissed);

        public void PassAnswered() { if (Phase != BossPhase.Passes) return; PassesHit++; FinishPass(); }
        public void PassMissed() { if (Phase != BossPhase.Passes) return; PassesMissed++; FinishPass(); }

        void FinishPass()
        {
            if (--PassesLeft > 0) return;
            Won = PassesHit == 3;
            Phase = BossPhase.Defeated;
        }

        public void NodeKilled()
        {
            if (Phase != BossPhase.Nodes) return;
            if (--NodesLeft == 0) Phase = BossPhase.Core;
        }

        public void CoreWordAnswered()
        {
            if (Phase != BossPhase.Core) return;
            if (--CoreWordsLeft == 0) Phase = BossPhase.Support;
        }

        public void FinalWordAnswered()
        {
            if (Phase != BossPhase.Support) return;
            Won = true;
            Phase = BossPhase.Defeated;
        }

        public void CloseCore(double now) { if (Phase == BossPhase.Core || Phase == BossPhase.Support) CoreClosedUntil = now + 2; }
        public bool CoreOpen(double now) => now >= CoreClosedUntil;
    }
}
