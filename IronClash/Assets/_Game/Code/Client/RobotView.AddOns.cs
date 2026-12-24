using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The weapons and shields bolted onto a robot: the owner's models, one made for each robot and add-on, placed as the
    /// owner's layouts say (Core/Runtime/Data/Fittings.cs) and moved by what the simulation does with them.
    /// </summary>
    public sealed partial class RobotView
    {
        /// <summary>One fitted add-on weapon's model and its moving parts.</summary>
        sealed class Mounted
        {
            public Fit Fit;
            /// <summary>The whole part, in the robot's own space (it jabs and shakes as one).</summary>
            public Transform Root;
            public Vector3 Rest;
            public Transform Hammer;
            /// <summary>How far it has sunk once the robot is knocked out.</summary>
            public readonly Sagging Sag = new Sagging();
            public readonly List<(Transform part, Vector3 axis)> Spin = new List<(Transform, Vector3)>();
            /// <summary>The chainsaw's chain, one a bar.</summary>
            public List<SawChain> Chains;
            /// <summary>Flame nozzles or shocker tips.</summary>
            public readonly List<Transform> Effects = new List<Transform>();
            /// <summary>The middle of its working end, in the body's space.</summary>
            public Vector3 Tip;
            public Vector3 Out => Fit.Rear ? Vector3.back : Vector3.forward;
        }

        Mounted[] _mounts = new Mounted[0];
        Fit[] _weaponFits = new Fit[0], _shieldFits = new Fit[0];
        bool _longHammer;
        /// <summary>Bolt's front shield covers its claws: they are put away while it holds, and come out if it breaks.</summary>
        int _coversClaws = -1;
        Material _painted;

        // The hammers are modelled at the bottom of their swing; in the fight they are carried raised, clear of the other robot
        const float HammerRaised = -38f, HammerWindup = -24f, ShockerJab = 0.12f;

        static float HammerAngle(float windup, float strike) => HammerRaised * (1f - Mathf.Min(1.05f, strike)) + HammerWindup * windup;

        /// <summary>Finds where this robot's add-ons sit (the pair decides), and swaps in Anvil's longer arm beside them.</summary>
        void PlanAddOns()
        {
            var worn = new List<AddOnDef>();
            foreach (var w in _sim.AddOnWeapons) worn.Add(AddOnDef.Of(w.Def));
            foreach (var s in _sim.Shields) worn.Add(AddOnDef.Of(s.Def));
            var fits = Fittings.For(Built, worn);
            int n = _sim.AddOnWeapons.Length;
            _weaponFits = new Fit[n];
            _shieldFits = new Fit[_sim.Shields.Length];
            for (int i = 0; i < fits.Length; i++)
                if (i < n) _weaponFits[i] = fits[i];
                else _shieldFits[i - n] = fits[i];

            if (_modelWeapon == null || !(Fittings.HammerModel(Built, worn) is string arm)) return;
            var source = Resources.Load<GameObject>("AddOns/" + arm);
            if (source == null) return;
            var inst = Instantiate(source, _body, false);
            inst.name = "LongHammer";
            Transform hammer = null;
            foreach (var t in Children(inst.transform))
                if (t.name == "MOVE_Hammer") hammer = t;
                else if (t.name != "Fulcrum" && !t.name.EndsWith("_LOW")) DestroyImmediate(t.gameObject);
            if (hammer == null) { DestroyImmediate(inst); return; }
            Recolour(inst);
            _modelWeapon.gameObject.SetActive(false);
            _modelWeapon = hammer;
            _longHammer = true;
        }

        static List<Transform> Children(Transform t)
        {
            var list = new List<Transform>();
            foreach (Transform c in t) list.Add(c);
            return list;
        }

        /// <summary>
        /// Puts one of the owner's models on the robot. The holder it hangs from stands in the part's middle, so a part torn
        /// off tumbles about itself; the model inside keeps the robot's own space, turned, moved and sized by the layout.
        /// </summary>
        Transform Mount(Fit fit, string name, out Transform root)
        {
            root = null;
            var model = fit != null ? Resources.Load<GameObject>("AddOns/" + fit.Model) : null;
            if (model == null) { if (fit != null) Debug.LogError($"[IronClash] no model AddOns/{fit.Model}"); return null; }
            var holder = new GameObject(name).transform;
            holder.SetParent(_body, false);
            root = new GameObject("Fit").transform;
            root.SetParent(holder, false);
            root.localPosition = new Vector3(fit.X, fit.Y, fit.Z);
            root.localRotation = Quaternion.Euler(0f, fit.Turned ? 180f : 0f, 0f);
            root.localScale = new Vector3(fit.Wide, fit.Tall, fit.Long);
            var inst = Instantiate(model, root, false);
            inst.name = model.name;
            // Anvil's models each bring its longer arm; that one is fitted once, by PlanAddOns
            if (inst.transform.Find("Fulcrum") != null)
                foreach (var t in Children(inst.transform))
                    if (t.name.StartsWith("Fulcrum") || t.name.StartsWith("MOVE_")) DestroyImmediate(t.gameObject);
            Recolour(inst);

            Vector3 lo = Vector3.one * 99f, hi = -lo;
            foreach (var p in Points(root, 7)) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            if (lo.x > hi.x) return holder;
            var middle = (lo + hi) * 0.5f;
            holder.localPosition = middle;
            root.localPosition -= middle;
            return holder;
        }

        /// <summary>Every <paramref name="step"/>th point of a part's close-up meshes, in the body's space.</summary>
        IEnumerable<Vector3> Points(Transform part, int step)
        {
            foreach (var f in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable || f.name.EndsWith("_LOW")) continue;
                var toBody = _body.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var verts = f.sharedMesh.vertices;
                for (int i = 0; i < verts.Length; i += step) yield return toBody.MultiplyPoint3x4(verts[i]);
            }
        }

        /// <summary>An add-on weapon's model, or null when there is none for this robot.</summary>
        Transform MountWeapon(int slot, WeaponDef w)
        {
            var holder = Mount(_weaponFits[slot], "AddOn" + slot, out var root);
            if (holder == null) return null;
            var m = _mounts[slot] = new Mounted { Fit = _weaponFits[slot], Root = root, Rest = root.localPosition };
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "MOVE_Hammer") m.Hammer = t;
                else if (t.name.StartsWith("SPIN_")) m.Spin.Add((t, t.name.StartsWith("SPIN_X") ? Vector3.right : Vector3.up)); // Blender's Z is up
                else if (t.name.StartsWith("FX_")) m.Effects.Add(t);
            }
            m.Chains = SawChain.Find(root);
            var end = m.Hammer != null ? m.Hammer : m.Spin.Count > 0 ? m.Spin[0].part : root;
            _addOnTips[slot] = StrikingEnd(end, 0.25f, out _, m.Fit.Rear);
            var sum = Vector3.zero;
            if (m.Effects.Count > 0)
            {
                foreach (var e in m.Effects) sum += _body.InverseTransformPoint(e.position);
                m.Tip = sum / m.Effects.Count;
            }
            else if (_addOnTips[slot].Length > 0)
            {
                foreach (var p in _addOnTips[slot]) sum += _body.InverseTransformPoint(end.TransformPoint(p));
                m.Tip = sum / _addOnTips[slot].Length;
            }
            PoseAddOnPart(slot, w.Type, 0f, 0f);
            return holder;
        }

        /// <summary>A shield's model. Bolt's front shield sits where its claws are, so they are put away behind it.</summary>
        bool MountShield(int i)
        {
            var holder = Mount(_shieldFits[i], "Shield_" + _sim.Shields[i].Def.Type, out _);
            if (holder == null) return false;
            _shieldParts[i] = holder.gameObject;
            if (_sim.Shields[i].Def.Type == ShieldType.FrontShield && Built.BaseWeapon == WeaponType.ShockClaws && _modelWeapon != null)
            {
                _coversClaws = i;
                _modelWeapon.gameObject.SetActive(false);
                if (_rod != null) { Destroy(_rod.gameObject); _rod = null; }
            }
            return true;
        }

        /// <summary>The robot's own paint on a model's painted zone.</summary>
        void Recolour(GameObject inst)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("M_Primary")) continue;
                    if (_painted == null)
                    {
                        _painted = new Material(mats[i]);
                        SetBodyPaint(_painted, _paint);
                    }
                    mats[i] = _painted;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>This weapon (an add-on, or -1 for the base weapon) is mounted at the back.</summary>
        public bool AtBack(int addOn) => addOn >= 0 && addOn < _mounts.Length && _mounts[addOn] != null && _mounts[addOn].Fit.Rear;

        /// <summary>How far from its centre a robot stands off to use a weapon in a finishing move: at its own edge, or further back
        /// when the weapon stands out beyond it, so that it bites in without the robot driving through.</summary>
        public float StandOff(int addOn)
        {
            const float bite = 0.4f;
            if (addOn >= 0 && addOn < _mounts.Length && _mounts[addOn] is Mounted m)
            {
                float edge = _sim.Def.Edge(m.Fit.Rear);
                return _sim.AddOnWeapons[addOn].Def.Type == WeaponType.Flamethrower ? edge : Mathf.Max(edge, Mathf.Abs(m.Fit.Reach) * _sim.Def.Scale - bite);
            }
            return _longHammer && _sim.Primary != null ? Mathf.Max(Front, Front + _sim.Primary.Def.Range - bite) : Front;
        }

        /// <summary>How fast an add-on's chain runs, in metres a second (check sheets).</summary>
        public float ChainSpeed(int addOn) => _mounts[addOn]?.Chains.Count > 0 ? _mounts[addOn].Chains[0].Speed : 0f;

        void PoseAddOnPart(int i, WeaponType type, float windup, float strike)
        {
            var m = _mounts[i];
            if (m == null) return;
            // The hammer is carried raised and comes down; the shocker lunges with its prongs
            if (m.Hammer != null) m.Hammer.localRotation = Quaternion.Euler(HammerAngle(windup, strike), 0f, 0f);
            else if (type == WeaponType.ElectricShocker) m.Root.localPosition = m.Rest + m.Out * (-0.05f * windup + ShockerJab * strike);
        }

        /// <summary>Add-on weapons: the hammer swings, the shocker lunges and arcs, blades spin, the chainsaw's chain runs, flames pour.</summary>
        void AnimateAddOnModel(int i, WeaponSim w)
        {
            var m = _mounts[i];
            var moving = m.Hammer != null ? m.Hammer : m.Root;
            bool strikes = w.Def.Mode == DamageMode.Burst;
            if (strikes && _addOnWasWinding[i] && !w.Winding)
            {
                _addOnSwing[i] = 0.0001f;
                _addOnReach[i] = StrikeReach(moving, _addOnTips[i], t => PoseAddOnPart(i, w.Def.Type, 0f, t));
                if (w.Def.Type == WeaponType.ElectricShocker && !_staged) Arc(m, w.Def);
            }
            _addOnWasWinding[i] = w.Winding;
            float windup = w.Winding ? 1f - w.WindupTimer / Mathf.Max(0.01f, w.Def.Windup) : 0f;
            float strike = 0f;
            if (_addOnSwing[i] > 0f)
            {
                _addOnSwing[i] += Time.deltaTime * 3.5f;
                strike = _addOnSwing[i] < 0.25f ? _addOnSwing[i] / 0.25f : Mathf.Lerp(1f, 0f, (_addOnSwing[i] - 0.25f) / 0.75f);
                if (_addOnSwing[i] >= 1f) _addOnSwing[i] = 0f;
            }
            bool posed = _staged && i == _poseAddOn;
            if (_staged) { windup = posed ? _poseWindup : 0f; strike = posed ? _poseStrike : 0f; }
            else strike *= _addOnReach[i];
            if (_held == i && strikes) { windup = 0f; strike = StrikeReach(moving, _addOnTips[i], t => PoseAddOnPart(i, w.Def.Type, 0f, t)); }
            if (m.Hammer != null) Sag(ref windup, ref strike, m.Sag, moving, _addOnTips[i], t => PoseAddOnPart(i, w.Def.Type, 0f, t));
            PoseAddOnPart(i, w.Def.Type, windup, strike);

            bool running = posed ? _poseSpin > 0f || _poseStrike > 0f : w.Firing && !_staged || _held == i && !strikes;
            foreach (var (part, axis) in m.Spin) part.Rotate(axis, (running ? 1600f : 240f * _life) * Time.deltaTime, Space.Self);
            // Ticking over all the time and fast while it cuts; it runs down and stops when the robot is knocked out, stunned or
            // without power (what stops an add-on in the rules; a jam only stops the base weapon)
            foreach (var chain in m.Chains) chain.Run(posed || !_sim.Disabled && _sim.StunTimer <= 0f && _sim.PowerCutTimer <= 0f, running);
            if (w.Def.Type == WeaponType.Chainsaw)
                m.Root.localPosition = m.Rest + (running ? Random.insideUnitSphere * 0.008f : Vector3.zero);
            if (w.Def.Type == WeaponType.Flamethrower && w.Firing && !_staged) Burn(m, w.Def); // after the fight only the finishing move's own flame
        }

        /// <summary>How far the strike goes past a point on the robot, in the world.</summary>
        float Beyond(Vector3 from, Vector3 dir, WeaponDef w) =>
            Mathf.Max(0.2f, _sim.Def.Edge(w.Rear) + w.Range - Vector3.Dot(from - transform.position, dir));

        /// <summary>The flame: out of each nozzle, as far as the weapon reaches in the rules.</summary>
        void Burn(Mounted m, WeaponDef w)
        {
            var dir = _body.TransformDirection(m.Out);
            foreach (var nozzle in m.Effects)
            {
                float length = Beyond(nozzle.position, dir, w);
                // A flame lives about half a second
                _fx.Fire(nozzle.position, dir * (length * 2f) + Random.insideUnitSphere * 0.5f, m.Effects.Count > 1 ? 2 : 3);
                if (Random.value < 0.5f) _fx.FlameJet(nozzle.position, dir, Mathf.Min(length, 1.5f * _sim.Def.Scale)); // the hot core
            }
        }

        /// <summary>The shocker's strike: a bolt from each tip across to the end of its reach.</summary>
        void Arc(Mounted m, WeaponDef w)
        {
            var dir = _body.TransformDirection(m.Out);
            foreach (var tip in m.Effects)
            {
                _fx.Bolt(tip.position, tip.position + dir * Beyond(tip.position, dir, w) + Random.insideUnitSphere * 0.12f + Vector3.up * 0.15f, 0.16f);
                _fx.Electric(tip.position, 6);
            }
        }
    }
}
