using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Matchmaking;

namespace IronClash.Core.Progression
{
    /// <summary>One saved set of add-ons for a robot (instance ids, in slot order; empty for an empty slot).</summary>
    [Serializable]
    public sealed class SavedLoadout
    {
        public string[] AddOnIds = new string[RobotDef.AddOnSlots];
    }

    /// <summary>
    /// The garage's quick fitting (Ideas.md, "garage quality of life"): fit the strongest add-ons in one tap, and keep three
    /// saved sets of add-ons per robot to switch between. The robot's fitted add-ons are always the active set; changing them
    /// changes that set. An add-on may sit in several sets, and on several robots, since only one robot fights at a time.
    /// </summary>
    public static class Loadouts
    {
        public const int Sets = 3;

        /// <summary>Gives the robot its three sets (an old save has none: the first takes what is fitted) and a valid active one.</summary>
        public static void Ensure(RobotInstance r)
        {
            if (r.Loadouts == null) r.Loadouts = new List<SavedLoadout>();
            r.Loadouts.RemoveAll(l => l == null); // a save written by something other than the game
            bool fresh = r.Loadouts.Count == 0;
            while (r.Loadouts.Count < Sets) r.Loadouts.Add(new SavedLoadout());
            if (r.Loadouts.Count > Sets) r.Loadouts.RemoveRange(Sets, r.Loadouts.Count - Sets);
            foreach (var l in r.Loadouts)
                if (l.AddOnIds == null || l.AddOnIds.Length != RobotDef.AddOnSlots)
                {
                    var old = l.AddOnIds;
                    l.AddOnIds = new string[RobotDef.AddOnSlots];
                    if (old != null) Array.Copy(old, l.AddOnIds, Math.Min(old.Length, RobotDef.AddOnSlots));
                }
            if (r.ActiveLoadout < 0 || r.ActiveLoadout >= Sets) r.ActiveLoadout = 0;
            if (fresh) Remember(r);
        }

        /// <summary>Stores what the robot has fitted as its active set.</summary>
        public static void Remember(RobotInstance r)
        {
            if (r.Loadouts == null || r.Loadouts.Count != Sets) { Ensure(r); return; }
            var set = r.Loadouts[r.ActiveLoadout].AddOnIds;
            for (int i = 0; i < set.Length; i++) set[i] = r.AddOnIds != null && i < r.AddOnIds.Length ? r.AddOnIds[i] : null;
        }

        /// <summary>
        /// Makes <paramref name="set"/> the active one and returns the add-ons to fit from it: those still owned
        /// (<paramref name="find"/> gives null for one that is gone), the robot can carry and that do not repeat a kind.
        /// <paramref name="dropped"/> counts the ones left out.
        /// </summary>
        public static List<AddOnInstance> Switch(RobotInstance r, int set, Func<string, AddOnInstance> find, out int dropped)
        {
            Ensure(r);
            Remember(r);
            r.ActiveLoadout = Math.Max(0, Math.Min(Sets - 1, set));
            return Usable(r, r.Loadouts[r.ActiveLoadout].AddOnIds, find, out dropped);
        }

        /// <summary>The add-ons of a set that can be fitted now (see <see cref="Switch"/>).</summary>
        public static List<AddOnInstance> Usable(RobotInstance r, string[] ids, Func<string, AddOnInstance> find, out int dropped)
        {
            dropped = 0;
            var list = new List<AddOnInstance>();
            var defs = new List<AddOnDef>();
            foreach (var id in ids)
            {
                if (string.IsNullOrEmpty(id)) continue;
                var a = find(id);
                if (a != null && a.Def != null)
                {
                    defs.Add(a.Def);
                    if (GameData.ValidateAddOns(r.Def, defs) == null) { list.Add(a); continue; }
                    defs.RemoveAt(defs.Count - 1);
                }
                dropped++;
            }
            return list;
        }

        /// <summary>
        /// The strongest add-ons the player owns for this robot, by a rule the player can predict: the kinds already fitted
        /// stay, each as the strongest copy owned (highest tier, then level); an empty slot gets a weapon if the robot carries
        /// no add-on weapon, otherwise a shield if it has none, otherwise another weapon. Only what the robot can carry, never
        /// two of a kind. Of equal copies, the one fitted is kept.
        /// <para>Not by power rating: in fights between bots, two shields (the highest power) lost nearly every time, and which
        /// weapon suits a robot depends on the robot. So the choice of kinds stays the player's.</para>
        /// </summary>
        public static List<AddOnInstance> Best(RobotInstance r, IEnumerable<AddOnInstance> owned)
        {
            var def = r.Def;
            var ids = r.AddOnIds ?? Array.Empty<string>();
            var pool = owned.Where(a => a?.Def != null && def.CanMount(a.Def)).ToList();
            AddOnInstance Strongest(IEnumerable<AddOnInstance> copies) => copies
                .OrderByDescending(a => (int)a.Def.Tier).ThenByDescending(a => a.Level)
                .ThenByDescending(a => PowerRating.Of(r, a)).ThenByDescending(a => Array.IndexOf(ids, a.InstanceId) >= 0)
                .FirstOrDefault();

            var best = new List<AddOnInstance>();
            bool Has(AddOnDef d) => best.Exists(x => SameKind(x.Def, d));
            // The kinds fitted now, each as the strongest copy
            foreach (var id in ids)
            {
                var now = string.IsNullOrEmpty(id) ? null : pool.Find(a => a.InstanceId == id);
                if (now == null || Has(now.Def) || best.Count >= RobotDef.AddOnSlots) continue;
                best.Add(Strongest(pool.Where(a => SameKind(a.Def, now.Def))));
            }
            // Empty slots: a weapon first, then a shield, then another weapon
            while (best.Count < RobotDef.AddOnSlots)
            {
                var free = pool.Where(a => !Has(a.Def)).ToList();
                if (free.Count == 0) break;
                bool weapon = best.Exists(x => x.Def.Kind == AddOnKind.Weapon), shield = best.Exists(x => x.Def.Kind == AddOnKind.Shield);
                var want = !weapon || shield ? AddOnKind.Weapon : AddOnKind.Shield;
                var pick = Strongest(free.Where(a => a.Def.Kind == want));
                if (pick == null && want == AddOnKind.Weapon && !shield) pick = Strongest(free); // only shields owned: one is better than none
                if (pick == null && want == AddOnKind.Shield) pick = Strongest(free.Where(a => a.Def.Kind == AddOnKind.Weapon)); // no shield owned
                if (pick == null) break;
                best.Add(pick);
            }
            return best;
        }

        static bool SameKind(AddOnDef a, AddOnDef b) =>
            a.Kind == b.Kind && (a.Kind == AddOnKind.Weapon ? a.Weapon.Type == b.Weapon.Type : a.Shield.Type == b.Shield.Type);
    }
}
