namespace IronClash.Core.Progression
{
    public enum FirstStep { None, Repair, Upgrade, Paint, Play }

    /// <summary>
    /// What a new player is shown after the First Fight: a first repair, a first upgrade and a first paint job, then
    /// their first match. The free repair runs while they do the other two, so nobody waits. Nothing here is forced.
    /// </summary>
    public static class FirstSteps
    {
        public const int Count = 4;

        /// <summary>The least damage the First Fight leaves on the robot, so there is something to repair.</summary>
        public const float FirstFightWear = 0.12f;

        /// <summary>Condition after the First Fight: ordinary lasting damage, but always some and never past Damaged.</summary>
        public static float ConditionAfterFirstFight(float before, float healthFractionAfter) =>
            System.Math.Max(0.5f, System.Math.Min(Persistence.AfterMatch(before, healthFractionAfter), before - FirstFightWear));

        /// <summary>The next step, leaving out any that cannot be done now (nothing damaged, upgrade not affordable).</summary>
        public static FirstStep Next(PlayerRecord r, bool somethingDamaged, bool canUpgrade)
        {
            if (r.MatchesAfterFirstFight > 0) return FirstStep.None;
            if (r.Repairs == 0 && somethingDamaged) return FirstStep.Repair;
            if (r.UpgradedRobots == 0 && canUpgrade) return FirstStep.Upgrade;
            if (r.PaintedRobots == 0) return FirstStep.Paint;
            return FirstStep.Play;
        }
    }
}
