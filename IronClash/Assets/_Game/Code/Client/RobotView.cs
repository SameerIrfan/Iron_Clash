using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Robot view: the finished model when one exists, otherwise a greybox chassis shaped by archetype, plus the
    /// base weapon, add-on weapons (smaller, on the side sockets) and shield plates that fall away when broken.
    /// Reads simulation state; never changes it.
    /// </summary>
    public sealed class RobotView : MonoBehaviour
    {
        RobotSim _sim;
        Fx _fx;
        Transform _body, _weaponPivot, _spinner;
        WeaponSim _spinnerOwner;
        Transform[] _addOnPivots = new Transform[0];
        // Add-on weapon models: the part that moves (MOVE), the part that spins (SPIN_*), and the move's rest pose
        Transform[] _addOnMove = new Transform[0], _addOnSpin = new Transform[0];
        Vector3[] _addOnRest = new Vector3[0];
        float[] _addOnSwing = new float[0];
        bool[] _addOnWasWinding = new bool[0];
        GameObject[] _shieldParts = new GameObject[0];
        bool[] _shieldDropped = new bool[0];
        Transform[] _wheels = new Transform[0];
        Vector3 _wheelAxis = Vector3.up; // greybox cylinders spin about their own up axis
        Vector3? _primarySocket, _secondarySocket, _addOn1Socket, _addOn2Socket;
        /// <summary>The model's own base weapon (WEAPON_Base in the FBX), animated by weapon type.</summary>
        Transform _modelWeapon, _modelSpin;
        Vector3 _modelWeaponRest;
        bool _wasWinding;
        float _swing;          // 0..1 visual swing progress for burst weapons
        float _finisherTimer;  // big swing played after a Final Blow
        float _smokeTimer;
        Color _paint;
        float _flash;
        Renderer[] _renderers;
        // Wear and scorch (IronClash/Robot shader): damage = 1 - health, and health starts at the robot's condition
        MaterialPropertyBlock _wearBlock;
        float _shownDamage = -1f;
        Material[][] _materials;
        static Material _flashMat;
        // Side armour (ArtBible 5): one plate comes off below 50% health, the other below 25%. The torn mounts spark.
        Transform[] _plates = new Transform[0];
        Vector3[] _plateMounts = new Vector3[0];
        Vector3[] _smokeSockets = new Vector3[0];
        int _platesOff;
        bool _rendered;
        float _sparkTimer;
        readonly System.Collections.Generic.List<GameObject> _debris = new System.Collections.Generic.List<GameObject>();

        /// <summary>The player's paint job (trim colour and finish). Null = the factory look.</summary>
        IronClash.Core.Progression.Customisation _custom;

        public static RobotView Create(RobotSim sim, Color paint, Fx fx, Transform parent, IronClash.Core.Progression.Customisation custom = null)
        {
            var go = new GameObject($"Robot {sim.Slot} {sim.Def.Name}");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<RobotView>();
            view._sim = sim;
            view._fx = fx;
            view._paint = paint;
            view._custom = custom;
            view.Build();
            return view;
        }

        public void Bind(RobotSim sim) => _sim = sim;

        void Build()
        {
            var def = _sim.Def;
            float r = def.Radius;
            var dark = new Color(0.16f, 0.17f, 0.19f);
            var metal = new Color(0.62f, 0.63f, 0.66f);

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);

            // Finished art replaces the greybox as soon as the Blender pipeline has produced it.
            var model = Resources.Load<GameObject>($"Robots/RB_{def.Archetype}_{def.Name.Replace(" ", "")}");
            if (model != null) BuildFromModel(model);
            else BuildGreyboxChassis(def, r, dark, metal);

            // The model carries its own base weapon (it is part of the robot's design); greybox robots get a stand-in
            if (_modelWeapon != null && _sim.Primary != null && _sim.Primary.Def.Type == def.BaseWeapon)
            {
                _weaponPivot = _modelWeapon;
                _modelWeaponRest = _modelWeapon.localPosition;
                if (_modelSpin != null) { _spinner = _modelSpin; _spinnerOwner = _sim.Primary; }
            }
            else
            {
                if (_modelWeapon != null) _modelWeapon.gameObject.SetActive(false); // tests may swap the base weapon
                _modelWeapon = null;
                if (_sim.Primary != null) _weaponPivot = BuildWeapon(_sim.Primary, -1);
            }
            int n = _sim.AddOnWeapons.Length;
            _addOnPivots = new Transform[n];
            _addOnMove = new Transform[n];
            _addOnSpin = new Transform[n];
            _addOnRest = new Vector3[n];
            _addOnSwing = new float[n];
            _addOnWasWinding = new bool[n];
            for (int i = 0; i < _sim.AddOnWeapons.Length; i++) _addOnPivots[i] = BuildWeapon(_sim.AddOnWeapons[i], i);
            BuildShields(r, metal);
            if (_custom != null) ApplyPaint(_custom);
            _renderers = GetComponentsInChildren<Renderer>(true);
            _materials = new Material[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++) _materials[i] = _renderers[i].sharedMaterials;
        }

        static readonly string[] TrimParts = { "Top", "Deck", "Spoiler", "Nose", "FrontPlate", "Wedge" };

        /// <summary>
        /// Paint (GDD 12, cosmetic only): the trim colour goes on the trim parts (the models' M_Accent zone, the greybox
        /// deck and plates) and the finish sets how the body paint shines. The body stays the corner colour in battle.
        /// </summary>
        void ApplyPaint(IronClash.Core.Progression.Customisation c)
        {
            var trim = Greybox.Hex(c.SecondaryColor);
            (float smooth, float metal) finish = c.FinishId switch { "matte" => (0.12f, 0f), "metallic" => (0.78f, 0.85f), _ => (0.45f, 0.1f) };
            Material body = null, trimMat = null;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    bool isBody = m.name.StartsWith("M_Primary") || (m.HasProperty("_BaseColor") && m.GetColor("_BaseColor") == _paint);
                    // Trim: the models' steel accent zone (M_Secondary is most of the body on some models and would hide the corner colour)
                    bool isTrim = m.name.StartsWith("M_Accent") || System.Array.IndexOf(TrimParts, r.gameObject.name) >= 0;
                    if (isBody)
                    {
                        if (body == null)
                        {
                            body = new Material(m);
                            if (body.HasProperty("_Smoothness")) body.SetFloat("_Smoothness", finish.smooth);
                            if (body.HasProperty("_Metallic")) body.SetFloat("_Metallic", finish.metal);
                        }
                        mats[i] = body;
                        changed = true;
                    }
                    else if (isTrim)
                    {
                        if (trimMat == null)
                        {
                            trimMat = new Material(m);
                            trimMat.SetColor("_BaseColor", trim);
                        }
                        mats[i] = trimMat;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>Hit flash: the robot shows solid white for a few frames and kicks, so every hit reads.</summary>
        public void Flash(float strength = 1f)
        {
            if (_flashMat == null) _flashMat = Greybox.Mat(Color.white, unlit: true);
            if (_flash <= 0f)
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] == null || _renderers[i] is ParticleSystemRenderer) continue;
                    var m = new Material[_materials[i].Length];
                    for (int j = 0; j < m.Length; j++) m[j] = _flashMat;
                    _renderers[i].sharedMaterials = m;
                }
            _flash = 0.05f + 0.03f * strength;
            _body.localScale = Vector3.one * (1f + 0.06f * strength);
        }

        void UpdateFlash()
        {
            if (_body.localScale.x > 1f) _body.localScale = Vector3.MoveTowards(_body.localScale, Vector3.one, Time.deltaTime * 0.8f);
            if (_flash <= 0f) return;
            _flash -= Time.deltaTime;
            if (_flash > 0f) return;
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null && !(_renderers[i] is ParticleSystemRenderer)) _renderers[i].sharedMaterials = _materials[i];
        }

        /// <summary>Shield plates: hazard-striped steel on the zones each shield covers.</summary>
        void BuildShields(float r, Color metal)
        {
            _shieldParts = new GameObject[_sim.Shields.Length];
            _shieldDropped = new bool[_sim.Shields.Length];
            var stripe = new Color(0.95f, 0.75f, 0.1f);
            for (int i = 0; i < _sim.Shields.Length; i++)
            {
                var def = _sim.Shields[i].Def;
                var root = new GameObject("Shield_" + def.Type).transform;
                root.SetParent(_body, false);
                _shieldParts[i] = root.gameObject;
                if (BuildShieldModel(def, root, r)) continue;
                // Sized to sit snugly on the robot: low, thin plates just outside the wheels and bumpers
                if (def.Protects(HitZone.Front))
                {
                    var plate = Greybox.Box(root, new Vector3(0, 0.34f, r * 0.98f), new Vector3(r * 1.4f, 0.42f, 0.07f), metal, "ShieldFront");
                    plate.transform.localRotation = Quaternion.Euler(-20f, 0, 0);
                    Greybox.Box(root, new Vector3(0, 0.44f, r * 1.0f), new Vector3(r * 1.1f, 0.06f, 0.03f), stripe, "Stripe");
                }
                if (def.Protects(HitZone.Side))
                    foreach (var x in new[] { -1f, 1f })
                    {
                        Greybox.Box(root, new Vector3(x * r * 0.97f, 0.28f, 0), new Vector3(0.05f, 0.3f, r * 1.3f), metal, "ShieldSide");
                        Greybox.Box(root, new Vector3(x * r * 1.0f, 0.3f, 0), new Vector3(0.02f, 0.06f, r * 1.0f), stripe, "Stripe");
                    }
                if (def.Protects(HitZone.Rear))
                    Greybox.Box(root, new Vector3(0, 0.36f, -r * 0.92f), new Vector3(r * 1.3f, 0.36f, 0.07f), metal, "ShieldRear");
                _shieldParts[i] = root.gameObject;
            }
        }

        /// <summary>
        /// Shield models (built for a 1 m robot, scaled to this one): the Front Shield across the nose; Wrap Armour as a
        /// skirt down each side (mirrored for the far side) and a plate across the back.
        /// </summary>
        bool BuildShieldModel(ShieldDef def, Transform root, float r)
        {
            var model = Resources.Load<GameObject>("Shields/SH_" + def.Type);
            if (model == null) return false;
            if (def.Type == ShieldType.FrontShield)
            {
                var inst = Instantiate(model, root, false);
                inst.transform.localPosition = new Vector3(0f, 0.12f, r * 0.98f);
                inst.transform.localScale = new Vector3(r, 1f, 1f);
                inst.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                return true;
            }
            foreach (var side in new[] { 1f, -1f })
            {
                // One instance per side: the skirt runs the robot's length; the rear plate is kept on the first only
                var inst = Instantiate(model, root, false);
                var skirt = inst.transform.Find("Side");
                var rear = inst.transform.Find("Rear");
                // Turn the skirt's outer (striped) face outwards, whichever way the export mirrored X
                var mf = skirt != null ? skirt.GetComponent<MeshFilter>() : null;
                float outward = mf != null && mf.sharedMesh.bounds.center.x < 0f ? -1f : 1f;
                float sx = side * outward;
                inst.transform.localPosition = new Vector3(side * r * 0.92f, 0.12f, 0f);
                inst.transform.localScale = new Vector3(sx, 1f, r);
                if (rear == null) continue;
                if (side < 0f) { rear.gameObject.SetActive(false); continue; }
                rear.localPosition = new Vector3(-side * r * 0.92f / sx, 0f, -0.9f);
                rear.localScale = new Vector3(r, 1f, 1f / r);
            }
            return true;
        }

        void BuildFromModel(GameObject model)
        {
            var inst = Instantiate(model, _body, false);
            inst.name = model.name;
            _wheelAxis = Vector3.right;
            var wheels = new System.Collections.Generic.List<Transform>();
            var plates = new System.Collections.Generic.List<Transform>();
            var smoke = new System.Collections.Generic.List<Vector3>();
            foreach (var child in inst.GetComponentsInChildren<Transform>(true))
            {
                // Sockets are read in the body's space, whatever nesting the FBX import produced.
                if (child.name.StartsWith("Wheel_")) wheels.Add(child);
                else if (child.name == "Plate_L" || child.name == "Plate_R") plates.Add(child);
                else if (child.name.StartsWith("FX_Smoke")) smoke.Add(_body.InverseTransformPoint(child.position));
                else if (child.name == "SOCKET_Primary") _primarySocket = _body.InverseTransformPoint(child.position);
                else if (child.name == "SOCKET_Secondary") _secondarySocket = _body.InverseTransformPoint(child.position);
                else if (child.name == "SOCKET_AddOn1") _addOn1Socket = _body.InverseTransformPoint(child.position);
                else if (child.name == "SOCKET_AddOn2") _addOn2Socket = _body.InverseTransformPoint(child.position);
                else if (child.name == "WEAPON_Base") _modelWeapon = child;
                else if (child.name.StartsWith("SPIN_")) _modelSpin = child;
            }
            _wheels = wheels.ToArray();
            _smokeSockets = smoke.ToArray();
            if (plates.Count == 2 && Random.value < 0.5f) plates.Reverse(); // either side can go first
            _plates = plates.ToArray();
            _plateMounts = new Vector3[_plates.Length];
            for (int i = 0; i < _plates.Length; i++) _plateMounts[i] = _body.InverseTransformPoint(_plates[i].position);

            // Recolour the primary paint zone (customisation stays cosmetic: GDD 12).
            Material painted = null;
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("M_Primary")) continue;
                    if (painted == null)
                    {
                        painted = new Material(mats[i]);
                        painted.SetColor("_BaseColor", _paint);
                    }
                    mats[i] = painted;
                }
                r.sharedMaterials = mats;
            }
        }

        void BuildGreyboxChassis(RobotDef def, float r, Color dark, Color metal)
        {
            // Chassis by archetype: shape language from the art bible.
            switch (def.Archetype)
            {
                case Archetype.Juggernaut:
                case Archetype.Vanguard:
                    Greybox.Box(_body, new Vector3(0, 0.35f, 0), new Vector3(r * 1.9f, 0.5f, r * 1.7f), _paint, "Hull");
                    var wedge = Greybox.Box(_body, new Vector3(0, 0.45f, r * 0.75f), new Vector3(r * 1.9f, 0.12f, r * 0.7f), metal, "Wedge");
                    wedge.transform.localRotation = Quaternion.Euler(25f, 0, 0);
                    Greybox.Box(_body, new Vector3(0, 0.7f, -r * 0.2f), new Vector3(r * 1.2f, 0.25f, r * 0.9f), dark, "Deck");
                    break;
                case Archetype.Striker:
                case Archetype.Ripper:
                    Greybox.Box(_body, new Vector3(0, 0.35f, 0), new Vector3(r * 1.3f, 0.35f, r * 1.9f), _paint, "Hull");
                    var nose = Greybox.Box(_body, new Vector3(0, 0.32f, r * 0.95f), new Vector3(r * 0.9f, 0.25f, r * 0.5f), metal, "Nose");
                    nose.transform.localRotation = Quaternion.Euler(15f, 0, 0);
                    Greybox.Box(_body, new Vector3(0, 0.62f, -r * 0.4f), new Vector3(r * 0.7f, 0.2f, r * 0.6f), dark, "Spoiler");
                    break;
                default: // Brawler
                    Greybox.Box(_body, new Vector3(0, 0.45f, 0), new Vector3(r * 1.6f, 0.6f, r * 1.6f), _paint, "Hull");
                    Greybox.Box(_body, new Vector3(0, 0.82f, -r * 0.1f), new Vector3(r * 1.1f, 0.18f, r * 1.0f), dark, "Top");
                    Greybox.Box(_body, new Vector3(0, 0.45f, r * 0.82f), new Vector3(r * 1.5f, 0.45f, 0.08f), metal, "ShieldFront");
                    break;
            }

            // Drive
            if (def.Drive == DriveType.Treads)
            {
                Greybox.Box(_body, new Vector3(-r * 0.95f, 0.25f, 0), new Vector3(0.3f, 0.5f, r * 1.9f), dark, "TreadL");
                Greybox.Box(_body, new Vector3(r * 0.95f, 0.25f, 0), new Vector3(0.3f, 0.5f, r * 1.9f), dark, "TreadR");
            }
            else
            {
                _wheels = new Transform[4];
                int i = 0;
                foreach (var x in new[] { -1f, 1f })
                foreach (var z in new[] { -1f, 1f })
                {
                    var w = Greybox.Prim(PrimitiveType.Cylinder, _body, new Vector3(x * r * 0.88f, 0.28f, z * r * 0.55f),
                        new Vector3(0.56f, 0.1f, 0.56f), dark, "Wheel");
                    w.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                    _wheels[i++] = w.transform;
                }
            }
        }

        /// <summary>Builds a weapon: slot -1 is the base weapon, 0 and 1 are add-ons (right and left side, smaller).</summary>
        Transform BuildWeapon(WeaponSim sim, int slot)
        {
            var w = sim.Def;
            float r = _sim.Def.Radius;
            var metal = new Color(0.72f, 0.73f, 0.76f);
            var dark = new Color(0.2f, 0.2f, 0.22f);
            var accent = new Color(0.95f, 0.55f, 0.1f);
            bool primary = slot < 0;
            var pivot = new GameObject(primary ? "BaseWeapon" : "AddOn" + slot).transform;
            pivot.SetParent(_body, false);
            float side = slot == 1 ? -1f : 1f;
            pivot.localPosition = primary
                ? _primarySocket ?? new Vector3(0, 0.9f, r * 0.35f)
                : (slot == 0 ? _addOn1Socket ?? _secondarySocket : _addOn2Socket) ?? new Vector3(side * r * 0.62f, 0.75f, r * 0.5f);
            if (!primary)
            {
                // The owner's add-on weapon modules (ArtSource/blender/build_addons.py), bolted on the socket
                var model = Resources.Load<GameObject>("Weapons/WP_" + w.Type);
                if (model != null)
                {
                    var inst = Instantiate(model, pivot, false);
                    inst.name = model.name;
                    foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "MOVE") { _addOnMove[slot] = t; _addOnRest[slot] = t.localPosition; }
                        else if (t.name.StartsWith("SPIN_")) _addOnSpin[slot] = t;
                    }
                    return pivot;
                }
                pivot.localScale = Vector3.one * 0.7f; // greybox stand-in: a smaller auxiliary version
            }

            float reach = r + w.Range;
            switch (w.Type)
            {
                case WeaponType.SledgeHammer:
                    Greybox.Box(pivot, new Vector3(0, 0, reach * 0.45f), new Vector3(0.14f, 0.14f, reach * 0.9f), dark, "Shaft");
                    Greybox.Box(pivot, new Vector3(0, -0.1f, reach * 0.9f), new Vector3(0.7f, 0.45f, 0.45f), metal, "Head");
                    break;
                case WeaponType.Flamethrower:
                    var nozzle = Greybox.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, -0.2f, r * 0.8f), new Vector3(0.22f, r * 0.45f, 0.22f), dark, "Nozzle");
                    nozzle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                    Greybox.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, -0.05f, -r * 0.2f), new Vector3(0.4f, 0.3f, 0.4f), accent, "Tank");
                    break;
                case WeaponType.Chainsaw:
                    Greybox.Box(pivot, new Vector3(0, -0.3f, r * 0.75f + w.Range * 0.5f), new Vector3(0.08f, 0.28f, w.Range + r * 0.5f), metal, "Bar");
                    Greybox.Box(pivot, new Vector3(0, -0.3f, r * 0.3f), new Vector3(0.3f, 0.35f, 0.4f), accent, "Motor");
                    break;
                case WeaponType.ElectricShocker:
                    Greybox.Box(pivot, new Vector3(-0.15f, -0.3f, r * 0.7f + w.Range * 0.4f), new Vector3(0.06f, 0.06f, w.Range * 0.8f + r * 0.4f), dark, "ProngL");
                    Greybox.Box(pivot, new Vector3(0.15f, -0.3f, r * 0.7f + w.Range * 0.4f), new Vector3(0.06f, 0.06f, w.Range * 0.8f + r * 0.4f), dark, "ProngR");
                    Greybox.Prim(PrimitiveType.Sphere, pivot, new Vector3(0, -0.2f, r * 0.4f), Vector3.one * 0.35f, new Color(0.3f, 0.8f, 1f), "Coil", unlit: true);
                    break;
                case WeaponType.ShockClaws:
                    foreach (var x in new[] { -0.28f, 0.28f })
                    {
                        var claw = Greybox.Box(pivot, new Vector3(x, -0.45f, r * 0.75f + w.Range * 0.35f), new Vector3(0.12f, 0.16f, w.Range * 0.7f), metal, "Claw");
                        claw.transform.localRotation = Quaternion.Euler(12f, -x * 30f, 0);
                        Greybox.Prim(PrimitiveType.Sphere, pivot, new Vector3(x, -0.5f, r * 0.75f + w.Range * 0.7f), Vector3.one * 0.14f, new Color(0.35f, 0.8f, 1f), "ClawTip", unlit: true);
                    }
                    break;
                case WeaponType.Rammer:
                    Greybox.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, -0.35f, r * 0.6f), new Vector3(0.22f, r * 0.4f, 0.22f), metal, "Piston").transform.localRotation = Quaternion.Euler(90f, 0, 0);
                    Greybox.Box(pivot, new Vector3(0, -0.35f, r * 0.75f + w.Range * 0.5f), new Vector3(0.55f, 0.4f, 0.25f), dark, "RamHead");
                    break;
                case WeaponType.Wedge:
                    var wedge = Greybox.Box(pivot, new Vector3(0, -0.6f, r * 0.85f), new Vector3(r * 1.9f, 0.08f, r * 0.8f), metal, "Wedge");
                    wedge.transform.localRotation = Quaternion.Euler(18f, 0, 0);
                    break;
                case WeaponType.SpikeLance:
                    foreach (var x in new[] { -0.18f, 0.18f })
                        Greybox.Box(pivot, new Vector3(x, -0.45f, r * 0.7f + w.Range * 0.5f), new Vector3(0.08f, 0.08f, w.Range + r * 0.4f), metal, "Spike");
                    break;
                case WeaponType.SawDisc:
                    _spinner = new GameObject("Saw").transform;
                    _spinnerOwner = sim;
                    _spinner.SetParent(pivot, false);
                    _spinner.localPosition = new Vector3(0, -0.35f, r * 0.75f + w.Range * 0.4f);
                    var disc = Greybox.Prim(PrimitiveType.Cylinder, _spinner, Vector3.zero, new Vector3(0.75f, 0.03f, 0.75f), metal, "Disc");
                    disc.transform.localRotation = Quaternion.Euler(0, 0, 90f); // vertical saw
                    break;
                case WeaponType.LifterForks:
                    foreach (var x in new[] { -0.3f, 0.3f })
                        Greybox.Box(pivot, new Vector3(x, -0.62f, r * 0.75f + w.Range * 0.45f), new Vector3(0.14f, 0.06f, w.Range + r * 0.3f), accent, "Fork");
                    break;
                case WeaponType.SpinningBlade:
                    // Horizontal bar spinner; its tips trace the weapon's full 360° reach.
                    _spinnerOwner = sim;
                    _spinner = new GameObject("Spinner").transform;
                    _spinner.SetParent(pivot, false);
                    _spinner.localPosition = new Vector3(0, -0.05f, -r * 0.35f);
                    Greybox.Box(_spinner, Vector3.zero, new Vector3((r + w.Range) * 1.9f, 0.08f, 0.32f), metal, "Bar");
                    Greybox.Box(_spinner, new Vector3((r + w.Range) * 0.9f, 0, 0), new Vector3(0.2f, 0.12f, 0.42f), accent, "TipA");
                    Greybox.Box(_spinner, new Vector3(-(r + w.Range) * 0.9f, 0, 0), new Vector3(0.2f, 0.12f, 0.42f), accent, "TipB");
                    Greybox.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0, -0.12f, -r * 0.35f), new Vector3(0.35f, 0.1f, 0.35f), dark, "Hub");
                    break;
                default:
                    Greybox.Box(pivot, new Vector3(0, -0.2f, r * 0.8f), new Vector3(0.3f, 0.3f, w.Range), metal, w.Type.ToString());
                    break;
            }
            return pivot;
        }

        public void PlayFinisher() => _finisherTimer = 1.0f;

        /// <summary>Places the robot between two simulation snapshots and animates parts.</summary>
        public void Render(Vec2 prevPos, float prevHeading, float alpha)
        {
            var pos = Vector3.Lerp(Greybox.World(prevPos), Greybox.World(_sim.Pos), alpha);
            float heading = Mathf.LerpAngle(prevHeading * Mathf.Rad2Deg, _sim.Heading * Mathf.Rad2Deg, alpha);
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, heading, 0));

            float forwardSpeed = Vector3.Dot(Greybox.World(_sim.Vel + _sim.Knock), transform.forward);
            foreach (var w in _wheels) w.Rotate(_wheelAxis, forwardSpeed * 190f * Time.deltaTime, Space.Self);

            AnimateWeapon();
            DropBrokenShields();
            UpdateFlash();

            // Damage read-out: wear and scorch on the paint, smoke once badly hurt, tilt when disabled.
            float hp = _sim.HealthFraction;
            ShowDamage(1f - hp);
            UpdatePlates(hp);
            _smokeTimer -= Time.deltaTime;
            if (hp < 0.35f && _smokeTimer <= 0f)
            {
                _fx.Smoke(_smokeSockets.Length > 0 ? _body.TransformPoint(_smokeSockets[Random.Range(0, _smokeSockets.Length)])
                                                   : transform.position + Vector3.up * 0.9f);
                _smokeTimer = Mathf.Lerp(0.05f, 0.3f, hp / 0.35f);
            }
            if (_sim.Disabled)
                _body.localRotation = Quaternion.Slerp(_body.localRotation, Quaternion.Euler(12f, 0, 18f), Time.deltaTime * 4f);
            if (_sim.StunTimer > 0f && Random.value < 0.3f)
                _fx.Electric(transform.position + Vector3.up * 0.6f + Random.insideUnitSphere * 0.5f, 2);
            _rendered = true;
        }

        /// <summary>
        /// Side plates come off as health drops: one at Heavily Damaged (below 50%), both at Critical (below 25%).
        /// In a fight the plate is thrown off and lands in the arena; a robot that starts below the line (low
        /// condition, the garage, the check sheet) is shown without it. Torn mounts spark from then on.
        /// </summary>
        void UpdatePlates(float hp)
        {
            int want = Mathf.Min(_plates.Length, hp < 0.25f ? 2 : hp < 0.5f ? 1 : 0);
            while (_platesOff < want)
            {
                var plate = _plates[_platesOff++];
                if (_rendered) ThrowPlate(plate);
                else plate.gameObject.SetActive(false);
            }
            if (_platesOff == 0 || _fx == null) return;
            _sparkTimer -= Time.deltaTime;
            if (_sparkTimer > 0f) return;
            _sparkTimer = Random.Range(0.3f, 1.1f) * (hp < 0.25f ? 0.6f : 1f);
            _fx.Sparks(_body.TransformPoint(_plateMounts[Random.Range(0, _platesOff)]) + Random.insideUnitSphere * 0.12f, 6);
        }

        void ThrowPlate(Transform plate)
        {
            // The plate leaves the robot: no more hit flashes or wear updates for it
            foreach (var r in plate.GetComponentsInChildren<Renderer>(true))
            {
                int i = System.Array.IndexOf(_renderers, r);
                if (i < 0) continue;
                r.sharedMaterials = _materials[i];
                _renderers[i] = null;
            }
            var arena = transform.parent;
            plate.SetParent(arena, true);
            _debris.Add(plate.gameObject);

            // Tumbles off on simple physics and settles on an invisible floor at the robot's ground level
            var floor = arena != null ? arena.Find("Debris Floor") : null;
            if (floor == null)
            {
                floor = new GameObject("Debris Floor").transform;
                floor.SetParent(arena, false);
                floor.position = new Vector3(transform.position.x, transform.position.y - 0.5f, transform.position.z);
                floor.gameObject.AddComponent<BoxCollider>().size = new Vector3(400f, 1f, 400f);
            }
            var box = plate.gameObject.AddComponent<BoxCollider>();
            var mf = plate.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var b = mf.sharedMesh.bounds;
                box.center = b.center;
                box.size = Vector3.Max(b.size, Vector3.one * 0.05f);
            }
            var rb = plate.gameObject.AddComponent<Rigidbody>();
            rb.mass = 4f;
            var outward = plate.position - transform.position;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.001f ? outward.normalized : transform.right;
            rb.linearVelocity = outward * Random.Range(2.2f, 3.6f) + Vector3.up * Random.Range(3f, 4.2f);
            rb.angularVelocity = Random.insideUnitSphere * 9f;
            Debug.Log($"[IronClash] {name} lost {plate.name} at {_sim.HealthFraction:P0} health");
            if (_fx != null)
            {
                _fx.Sparks(plate.position, 26);
                _fx.Dust(plate.position, 6);
            }
        }

        void OnDestroy()
        {
            foreach (var d in _debris) if (d != null) Destroy(d);
        }

        enum BaseMotion { Swing, Jab, Lift, None }

        static BaseMotion MotionOf(WeaponType t) => t switch
        {
            WeaponType.SledgeHammer => BaseMotion.Swing,
            WeaponType.Rammer or WeaponType.SpikeLance or WeaponType.ShockClaws => BaseMotion.Jab,
            WeaponType.Wedge or WeaponType.LifterForks => BaseMotion.Lift,
            _ => BaseMotion.None,
        };

        /// <summary>
        /// The models' base weapons: the hammer arm rears back and slams down, rams, lances and claws pull back and
        /// punch forward, wedges, ploughs and forks snap up and settle. Saws spin (see the spinner below).
        /// </summary>
        void AnimateModelWeapon(WeaponSim w)
        {
            if (_wasWinding && !w.Winding) _swing = 0.0001f;
            _wasWinding = w.Winding;
            float windup = w.Winding ? 1f - w.WindupTimer / Mathf.Max(0.01f, w.Def.Windup) : 0f;
            float strike = 0f;
            if (_swing > 0f)
            {
                _swing += Time.deltaTime * 3.5f;
                strike = _swing < 0.25f ? _swing / 0.25f : Mathf.Lerp(1f, 0f, (_swing - 0.25f) / 0.75f); // fast out, slower back
                if (_swing >= 1f) _swing = 0f;
            }
            if (_finisherTimer > 0f)
            {
                _finisherTimer -= Time.deltaTime;
                float t = 1f - _finisherTimer;
                windup = t < 0.5f ? t * 2f : 0f;
                strike = t < 0.5f ? 0f : Mathf.Clamp01(1f - (t - 0.5f) * 2f) * 1.3f;
            }
            switch (MotionOf(w.Def.Type))
            {
                case BaseMotion.Swing:
                    _modelWeapon.localRotation = Quaternion.Euler(-22f * windup + 48f * strike, 0f, 0f);
                    break;
                case BaseMotion.Jab:
                    _modelWeapon.localPosition = _modelWeaponRest + Vector3.forward * (-0.08f * windup + 0.34f * strike);
                    break;
                case BaseMotion.Lift:
                    _modelWeapon.localRotation = Quaternion.Euler(4f * windup - 30f * strike, 0f, 0f);
                    break;
            }
        }

        void AnimateWeapon()
        {
            var primary = _sim.Primary;
            if (_modelWeapon != null && primary != null && primary.Def.Mode == DamageMode.Burst)
                AnimateModelWeapon(primary);
            else if (_weaponPivot != null && primary != null)
            {
                switch (primary.Def.Mode)
                {
                    case DamageMode.Burst:
                        // Raise during wind-up, slam down when it releases, then recover.
                        if (_wasWinding && !primary.Winding) _swing = 0.0001f;
                        _wasWinding = primary.Winding;
                        float angle = 0f;
                        if (_finisherTimer > 0f)
                        {
                            _finisherTimer -= Time.deltaTime;
                            float t = 1f - _finisherTimer;
                            angle = t < 0.5f ? Mathf.Lerp(0f, -110f, t * 2f) : Mathf.Lerp(-110f, 35f, (t - 0.5f) * 6f);
                        }
                        else if (primary.Winding)
                            angle = -80f * (1f - primary.WindupTimer / Mathf.Max(0.01f, primary.Def.Windup));
                        else if (_swing > 0f)
                        {
                            _swing += Time.deltaTime * 4f;
                            angle = Mathf.Lerp(30f, 0f, _swing);
                            if (_swing >= 1f) _swing = 0f;
                        }
                        _weaponPivot.localRotation = Quaternion.Euler(angle, 0, 0);
                        break;

                    case DamageMode.Continuous:
                        if (primary.Firing) Continuous(primary.Def.Type, _weaponPivot);
                        break;
                }
            }

            if (_spinner != null)
            {
                bool firing = _spinnerOwner != null && _spinnerOwner.Firing;
                bool vertical = _spinnerOwner != null && _spinnerOwner.Def.Type == WeaponType.SawDisc;
                _spinner.Rotate(vertical ? Vector3.right : Vector3.up, (firing ? 1800f : 360f) * Time.deltaTime, Space.Self);
            }

            for (int i = 0; i < _addOnPivots.Length && i < _sim.AddOnWeapons.Length; i++)
            {
                if (_addOnMove[i] != null || _addOnSpin[i] != null) { AnimateAddOnModel(i, _sim.AddOnWeapons[i]); continue; }
                var w = _sim.AddOnWeapons[i];
                if (w.Firing) Continuous(w.Def.Type, _addOnPivots[i]);
                else if (w.Def.Mode == DamageMode.Burst)
                    _addOnPivots[i].localRotation = Quaternion.Euler(w.Winding ? -50f * (1f - w.WindupTimer / Mathf.Max(0.01f, w.Def.Windup)) : 0f, 0, 0);
            }
        }

        /// <summary>Add-on weapon modules: the hammer swings, the shocker's prongs jab, the blade spins, the chainsaw buzzes, flames pour.</summary>
        void AnimateAddOnModel(int i, WeaponSim w)
        {
            if (_addOnWasWinding[i] && !w.Winding) _addOnSwing[i] = 0.0001f;
            _addOnWasWinding[i] = w.Winding;
            float windup = w.Winding ? 1f - w.WindupTimer / Mathf.Max(0.01f, w.Def.Windup) : 0f;
            float strike = 0f;
            if (_addOnSwing[i] > 0f)
            {
                _addOnSwing[i] += Time.deltaTime * 3.5f;
                strike = _addOnSwing[i] < 0.25f ? _addOnSwing[i] / 0.25f : Mathf.Lerp(1f, 0f, (_addOnSwing[i] - 0.25f) / 0.75f);
                if (_addOnSwing[i] >= 1f) _addOnSwing[i] = 0f;
            }
            var move = _addOnMove[i];
            if (move != null)
            {
                if (w.Def.Type == WeaponType.SledgeHammer) move.localRotation = Quaternion.Euler(-30f * windup + 55f * strike, 0f, 0f);
                else move.localPosition = _addOnRest[i] + Vector3.forward * (-0.05f * windup + 0.16f * strike);
            }
            if (_addOnSpin[i] != null)
                _addOnSpin[i].Rotate(Vector3.forward, (w.Firing ? 1600f : 240f) * Time.deltaTime, Space.Self);
            if (w.Firing) Continuous(w.Def.Type, _addOnPivots[i]);
        }

        /// <summary>Feeds the robot shader's _Damage (ArtBible 5): scratches and stripped paint grow, scorch from 25% damage on.</summary>
        void ShowDamage(float damage)
        {
            // eases towards the new value so a big hit spreads the scorch over a moment instead of popping
            float d = _shownDamage < 0f ? damage : Mathf.MoveTowards(_shownDamage, damage, Time.deltaTime * 1.5f);
            if (Mathf.Abs(d - _shownDamage) < 0.005f) return;
            _shownDamage = d;
            _wearBlock ??= new MaterialPropertyBlock();
            foreach (var r in _renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                r.GetPropertyBlock(_wearBlock);
                _wearBlock.SetFloat("_Damage", d);
                r.SetPropertyBlock(_wearBlock);
            }
        }

        /// <summary>A broken shield falls off the robot (the debris burst comes from the ShieldBroken event).</summary>
        void DropBrokenShields()
        {
            for (int i = 0; i < _shieldParts.Length && i < _sim.Shields.Length; i++)
            {
                if (_shieldDropped[i] || !_sim.Shields[i].Broken) continue;
                _shieldDropped[i] = true;
                _shieldParts[i].SetActive(false);
            }
        }

        void Continuous(WeaponType type, Transform pivot)
        {
            var fwd = transform.forward;
            var tip = pivot.position + fwd * (_sim.Def.Radius * 0.9f) + Vector3.down * 0.2f;
            switch (type)
            {
                case WeaponType.Flamethrower:
                    _fx.Fire(tip, (fwd * 7f + Random.insideUnitSphere * 1.2f), 3);
                    break;
                case WeaponType.Chainsaw:
                    pivot.localRotation = Quaternion.Euler(Random.Range(-2f, 2f), Random.Range(-1.5f, 1.5f), 0);
                    break;
            }
        }
    }
}
