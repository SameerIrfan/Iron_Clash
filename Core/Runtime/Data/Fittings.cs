using System;
using System.Collections.Generic;

namespace IronClash.Core.Data
{
    /// <summary>One add-on as it sits on a robot: which model it is and where the owner's layout puts it.</summary>
    public sealed class Fit
    {
        /// <summary>The model's id in the owner's pack ("BU-02").</summary>
        public string Model;
        /// <summary>The whole part turned round to the other end of the robot.</summary>
        public bool Turned;
        /// <summary>Moved right, up and forward (metres), after the turn.</summary>
        public float X, Y, Z;
        /// <summary>Resized across, along and upwards.</summary>
        public float Wide = 1f, Long = 1f, Tall = 1f;
        /// <summary>A weapon: how far its working end is from the robot's centre, forward positive, behind it negative.</summary>
        public float Reach;
        /// <summary>A weapon whose working end is at the back: it strikes what is behind the robot.</summary>
        public bool Rear => Reach < 0f;
    }

    /// <summary>
    /// Which add-ons each robot can carry, and how they sit on it. Every robot has its own model of each weapon and shield, made
    /// by the owner to fit it (ArtSource/OwnerArtPacks/Weapons); an add-on without a model for a robot cannot be
    /// fitted to it. The rules follow the models: a weapon mounted at the back hits behind, and one that stands out further than
    /// its usual range reaches as far as it looks. The table itself is written by a script (FittingTable.cs).
    /// </summary>
    public static partial class Fittings
    {
        sealed class Model
        {
            public readonly string Kind;
            public readonly float Reach, Hammer;
            public Model(string kind, float reach, float hammer = 0f) { Kind = kind; Reach = reach; Hammer = hammer; }
        }

        sealed class Pair
        {
            public readonly string First, Second, Hammer;
            public readonly Fit Place;

            public Pair(string first, string second, bool turned = false, float x = 0f, float y = 0f, float z = 0f,
                float wide = 1f, float long_ = 1f, float tall = 1f, string hammer = null)
            {
                First = first; Second = second; Hammer = hammer;
                Place = new Fit { Model = second, Turned = turned, X = x, Y = y, Z = z, Wide = wide, Long = long_, Tall = tall };
            }
        }

        sealed class Robot
        {
            public readonly Dictionary<string, Model> Models = new Dictionary<string, Model>();
            public readonly List<string> Alone = new List<string>();
            public readonly List<Pair> Pairs = new List<Pair>();
        }

        /// <summary>The add-on without its tier: "chainsaw_t2" is a "chainsaw".</summary>
        static string Kind(string id)
        {
            int t = id.LastIndexOf("_t", StringComparison.Ordinal);
            return t > 0 ? id.Substring(0, t) : id;
        }

        /// <summary>There is a model of this add-on for this robot.</summary>
        public static bool Has(RobotDef robot, string addOnId) => robot != null && addOnId != null && AloneModel(robot, Kind(addOnId)) != null;

        static string AloneModel(RobotDef robot, string kind)
        {
            if (!Table.TryGetValue(robot.Id, out var t)) return null;
            foreach (var m in t.Alone) if (t.Models[m].Kind == kind) return m;
            return null;
        }

        /// <summary>
        /// Where each of these add-ons sits, in the same order (an entry is null when the robot has no model of it). Two add-ons
        /// follow the owner's layout for that pair, whichever slot each is in.
        /// </summary>
        public static Fit[] For(RobotDef robot, IReadOnlyList<AddOnDef> addOns)
        {
            int n = addOns?.Count ?? 0;
            var fits = new Fit[n];
            if (n == 0 || !Table.TryGetValue(robot.Id, out var t)) return fits;
            var pair = PairFor(t, addOns, out bool swapped);
            for (int i = 0; i < n; i++)
            {
                if (addOns[i] == null) continue;
                Fit place = null;
                if (pair != null && i < 2) place = (i == 0) == swapped ? pair.Place : new Fit { Model = pair.First };
                else if (AloneModel(robot, Kind(addOns[i].Id)) is string m) place = new Fit { Model = m };
                if (place == null) continue;
                var f = new Fit { Model = place.Model, Turned = place.Turned, X = place.X, Y = place.Y, Z = place.Z, Wide = place.Wide, Long = place.Long, Tall = place.Tall };
                float reach = t.Models[f.Model].Reach;
                if (reach != 0f) f.Reach = (f.Turned ? -reach : reach) * f.Long + f.Z;
                fits[i] = f;
            }
            return fits;
        }

        static Pair PairFor(Robot t, IReadOnlyList<AddOnDef> addOns, out bool swapped)
        {
            swapped = false;
            if (addOns.Count < 2 || addOns[0] == null || addOns[1] == null) return null;
            string a = Kind(addOns[0].Id), b = Kind(addOns[1].Id);
            foreach (var p in t.Pairs)
            {
                string first = t.Models[p.First].Kind, second = t.Models[p.Second].Kind;
                if (first == a && second == b) return p;
                if (first == b && second == a) { swapped = true; return p; }
            }
            return null;
        }

        /// <summary>Anvil's own arm carries a longer hammer beside add-ons, so it clears them: the model it comes from, or null.</summary>
        public static string HammerModel(RobotDef robot, IReadOnlyList<AddOnDef> addOns)
        {
            if (addOns == null || !Table.TryGetValue(robot.Id, out var t)) return null;
            var pair = PairFor(t, addOns, out _);
            if (pair != null) return pair.Hammer;
            foreach (var a in addOns)
                if (a != null && AloneModel(robot, Kind(a.Id)) is string m && t.Models[m].Hammer > 0f) return m;
            return null;
        }

        /// <summary>The add-on weapon as this robot carries it: striking from the end it is mounted at, as far as its model reaches.</summary>
        public static WeaponDef Mounted(RobotDef robot, WeaponDef w, Fit fit)
        {
            if (w == null || fit == null || fit.Reach == 0f) return w;
            float edge = fit.Rear ? -robot.Body.Back : robot.Front;
            // A flame carries its own reach past the robot; everything else strikes with the metal itself
            float range = w.Type == WeaponType.Flamethrower ? w.Range : MathF.Max(w.Range, MathF.Abs(fit.Reach) * robot.Scale - edge);
            return fit.Rear || range != w.Range ? w.On(range, fit.Rear) : w;
        }

        /// <summary>The robot's base weapon beside these add-ons (Anvil's longer hammer reaches further).</summary>
        public static WeaponDef MountedBase(RobotDef robot, WeaponDef w, IReadOnlyList<AddOnDef> addOns)
        {
            if (w == null || w.Type != robot.BaseWeapon || !(HammerModel(robot, addOns) is string m)) return w;
            float range = MathF.Max(w.Range, Table[robot.Id].Models[m].Hammer * robot.Scale - robot.Front);
            return range != w.Range ? w.On(range, false) : w;
        }
    }
}
