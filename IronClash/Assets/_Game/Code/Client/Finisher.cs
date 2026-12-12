using IronClash.Core.Data;
using IronClash.Core.Economy;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The Final Blow finishing move (GDD 10.2): the winner drives in and the weapon that scored the knockout does its
    /// own signature move, and the better the timing, the more of the loser comes off. Every weapon has its own move.
    /// It plays as a short film: a low tracking shot on the way in, time slowing to a crawl into the hit, the picture
    /// freezing on impact, then the wreck coming apart in slow motion while the camera circles it.
    /// Pure show: the result was decided before it starts, and nothing here touches the simulation.
    /// </summary>
    public sealed class Finisher
    {
        enum Move { Slam, Grind, Zap, Punch, Skewer, Flip, Press, Inferno, Carve, Shred, Overload }

        readonly RobotView _winner, _loser;
        readonly Fx _fx;
        readonly CameraRig _cam;
        readonly FinalBlowRating _rating;
        readonly Move _move;
        readonly WeaponType _weapon;
        readonly int _addOn;
        readonly Vector3 _from, _stand, _dir, _loserAt;
        readonly float _fromHeading, _toHeading, _loserHeading, _approach, _moveTime, _dirYaw, _side;
        float _t, _tick, _fxTick, _sinceLand, _orbit;
        int _beat;
        bool _broken, _rose;

        /// <summary>Text key of the move's name; null for a missed Final Blow, which gets only a tap.</summary>
        public string NameKey { get; }
        /// <summary>The finishing hit has landed.</summary>
        public bool Landed => _broken;
        /// <summary>The wreck has come apart and the slow motion is over: the cinematic look can go.</summary>
        public bool Settled => _broken && _sinceLand > 2.4f;
        /// <summary>The weapon's running sound while the move uses it (saws, blades, flames); null when quiet.</summary>
        public string LoopSound { get; private set; }
        /// <summary>Seconds (of game time) until the results may cover the arena.</summary>
        public float Seconds { get; }
        /// <summary>How fast game time runs for the move's slow motion (1 = normal).</summary>
        public float TimeScale { get; private set; } = 1f;
        /// <summary>Plays the sounds of the finishing hit.</summary>
        public System.Action OnLanded;

        public static float Time01(float t, float from, float to) => Mathf.Clamp01((t - from) / Mathf.Max(0.001f, to - from));

        /// <param name="addOn">The add-on slot of the weapon, or -1 for the robot's base weapon.</param>
        public Finisher(RobotView winner, RobotView loser, WeaponType weapon, int addOn, FinalBlowRating rating, Fx fx, CameraRig cam, float arenaHalf)
        {
            _winner = winner;
            _loser = loser;
            _fx = fx;
            _cam = cam;
            _rating = rating;
            _weapon = weapon;
            _addOn = addOn;
            (_move, _moveTime) = weapon switch
            {
                WeaponType.SledgeHammer => (Move.Slam, 1.15f),
                WeaponType.SawDisc => (Move.Grind, 1.1f),
                WeaponType.ShockClaws => (Move.Zap, 1.0f),
                WeaponType.Rammer => (Move.Punch, 0.95f),
                WeaponType.SpikeLance => (Move.Skewer, 0.95f),
                WeaponType.LifterForks => (Move.Press, 1.45f),
                WeaponType.Flamethrower => (Move.Inferno, 1.5f),
                WeaponType.Chainsaw => (Move.Carve, 1.25f),
                WeaponType.SpinningBlade => (Move.Shred, 1.2f),
                WeaponType.ElectricShocker => (Move.Overload, 1.3f),
                _ => (Move.Flip, 1.2f),
            };
            if (rating == FinalBlowRating.Missed) { _move = Move.Punch; _moveTime = 0.5f; }
            else NameKey = "finisher." + weapon.ToString().ToLowerInvariant();

            _from = winner.transform.position;
            _loserAt = loser.transform.position;
            _fromHeading = winner.transform.eulerAngles.y;
            _loserHeading = loser.transform.eulerAngles.y;
            var d = _loserAt - _from;
            d.y = 0f;
            _dir = d.sqrMagnitude > 0.01f ? d.normalized : winner.transform.forward;
            _toHeading = Quaternion.LookRotation(_dir).eulerAngles.y;
            _dirYaw = _toHeading;
            float gap = _move == Move.Inferno ? 1.1f : 0.12f; // the flamethrower torches it from a little way off
            _stand = _loserAt - _dir * (winner.Front + loser.Extent(-_dir) + gap); // footprints just apart (Combat.Hull)
            _approach = Mathf.Clamp(Vector3.Distance(_from, _stand) / 14f, 0.25f, 0.8f);
            Seconds = _approach + _moveTime + (NameKey == null ? 0.7f : 1.5f);
            _side = CameraSide(Vector3.Lerp(_stand, _loserAt, 0.5f), _dirYaw, arenaHalf);
        }

        /// <summary>Films from whichever side keeps the camera inside the arena (+1 or -1 round from the line of attack).</summary>
        public static float CameraSide(Vector3 middle, float lineYaw, float arenaHalf)
        {
            float Out(float s)
            {
                var p = middle - Quaternion.Euler(0f, lineYaw + 75f * s, 0f) * Vector3.forward * 7f;
                return Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) - arenaHalf;
            }
            return Out(1f) <= Out(-1f) ? 1f : -1f;
        }

        Vector3 Middle(float height = 0.5f) => _loser.transform.position + Vector3.up * height;
        Vector3 Contact => Vector3.Lerp(_winner.transform.position, _loser.transform.position, 0.55f) + Vector3.up * 0.5f;
        Vector3 Tip => _winner.WeaponTip(_addOn);

        void Pose(float windup, float strike, float spin)
        {
            if (_addOn >= 0) _winner.PoseAddOn(_addOn, windup, strike, spin);
            else _winner.Pose(windup, strike, spin);
        }

        /// <param name="dt">Game time (slowed by the slow motion).</param>
        /// <param name="realDt">Real time, for the freeze and the camera.</param>
        public void Tick(float dt, float realDt)
        {
            float hit = _approach + _moveTime;
            _t += dt;
            _tick -= dt;
            _fxTick -= dt;
            if (_broken) _sinceLand += realDt;
            Slowdown(hit);
            Film(hit, realDt);
            if (!_rose && NameKey != null && _t >= hit - 0.5f) { _rose = true; GameAudio.Play("fb_rise", 0.8f); }

            float a = Time01(_t, 0f, _approach);
            a = 1f - (1f - a) * (1f - a);
            var at = Vector3.Lerp(_from, _stand, a);
            float heading = Mathf.LerpAngle(_fromHeading, _toHeading, Mathf.Clamp01(a * 2f));
            if (a < 1f && _tick <= 0f) { _tick = 0.05f; _fx.Dust(at + Vector3.up * 0.1f, 2); }

            float m = Time01(_t, _approach, hit); // the move, 0..1
            float after = Mathf.Max(0f, _t - hit);
            bool moving = m > 0f && !_broken;
            float windup = 0f, strike = 0f, spin = 0f;
            var loserAt = _loserAt;
            float lift = 0f, loserTurn = 0f;
            var tilt = Vector3.zero;
            var winnerTilt = Vector3.zero;
            bool ready = _fxTick <= 0f && moving;
            LoopSound = null;

            switch (_move)
            {
                case Move.Slam: // three blows, the last from furthest back
                {
                    float[] hits = { 0.3f, 0.6f, 1f };
                    float from = _beat == 0 ? 0f : _beat <= 2 ? hits[_beat - 1] : 1f;
                    float to = _beat <= 2 ? hits[_beat] : 1f;
                    float k = Time01(m, from, to);
                    windup = k < 0.7f ? k / 0.7f * (_beat == 2 ? 1.5f : 1f) : 0f;
                    strike = k >= 0.85f || after > 0f ? 1f : 0f;
                    if (_beat < 2 && m >= hits[_beat]) { _beat++; Hit(0.2f); _fx.WeaponHit(WeaponType.SledgeHammer, Middle(0.3f), _dir, 0.7f, false); }
                    if (after > 0f) strike = 1f - Time01(after, 0.2f, 0.7f);
                    break;
                }
                case Move.Grind: // leans on the saw
                    spin = 1f;
                    LoopSound = moving ? "saw_loop" : null;
                    at += _dir * (0.22f * Mathf.SmoothStep(0f, 1f, m)) + _winner.transform.right * (Mathf.Sin(_t * 70f) * 0.02f);
                    winnerTilt = new Vector3(-6f * m, 0f, Mathf.Sin(_t * 55f) * 2f * m);
                    if (m > 0.08f && ready) { _fxTick = 0.03f; _fx.WeaponGrind(WeaponType.SawDisc, Contact, _dir, true); _cam.Shake(0.06f); Scrape("sparks"); }
                    break;
                case Move.Zap: // claws in, current through
                    strike = Mathf.Clamp01(m * 5f) - Time01(after, 0.1f, 0.6f);
                    if (m > 0.15f && moving)
                    {
                        tilt = new Vector3(Mathf.Sin(_t * 83f), 0f, Mathf.Cos(_t * 71f)) * 4f;
                        lift = 0.06f * Mathf.Abs(Mathf.Sin(_t * 50f));
                        if (ready)
                        {
                            _fxTick = 0.04f;
                            var side = Vector3.Cross(Vector3.up, _dir) * 0.35f;
                            _fx.Bolt(Tip + side * (_beat % 2 == 0 ? 1f : -1f), Middle(0.6f) + Random.insideUnitSphere * 0.5f, 0.1f);
                            _fx.Electric(Middle(0.7f) + Random.insideUnitSphere * 0.7f, 20);
                            if (++_beat % 4 == 1) { GameAudio.Play("zap", 0.7f, 0.8f + 0.1f * (_beat % 3)); _fx.LightFlash(Middle(), new Color(0.55f, 0.8f, 1f), 4f); }
                        }
                    }
                    break;
                case Move.Punch: // backs off, then drives through
                {
                    float back = _rating == FinalBlowRating.Missed ? 0.5f : 2.0f;
                    at -= _dir * (back * (m < 0.65f ? Mathf.SmoothStep(0f, 1f, m / 0.65f) : 1f - Mathf.Pow((m - 0.65f) / 0.35f, 2f)));
                    windup = m < 0.9f ? m : 0f;
                    strike = m >= 0.97f ? 1f - Time01(after, 0.15f, 0.6f) : 0f;
                    loserAt += _dir * (Slide(after) * (_rating == FinalBlowRating.Missed ? 0.15f : 1f));
                    if (_beat == 0 && m > 0.65f) { _beat = 1; _fx.Steam(at - _dir * 0.8f + Vector3.up * 0.5f, -_dir, 4); GameAudio.Play("swing_ram", 0.8f); }
                    if (m > 0.65f && ready) { _fxTick = 0.04f; _fx.Dust(at + Vector3.up * 0.1f, 2); }
                    break;
                }
                case Move.Skewer: // a long run-up, and the loser goes with it
                    at -= _dir * (3f * (m < 0.6f ? Mathf.SmoothStep(0f, 1f, m / 0.6f) : 1f - Mathf.Pow((m - 0.6f) / 0.4f, 2f)));
                    strike = m > 0.85f ? 1f : 0f;
                    loserAt += _dir * Slide(after);
                    at += _dir * Slide(after);
                    if (m > 0.6f && ready) { _fxTick = 0.035f; _fx.Dust(at + Vector3.up * 0.1f, 2); }
                    if (after > 0f && after < 0.6f && _fxTick <= 0f) { _fxTick = 0.03f; _fx.Sparks(new Vector3(loserAt.x, 0.1f, loserAt.z), 4); }
                    break;
                case Move.Flip: // the wedge under it, and over it goes
                {
                    float throwAt = 0.35f;
                    windup = m < throwAt ? m / throwAt : 0f;
                    strike = m >= throwAt ? 1f - Time01(m, throwAt + 0.1f, 1f) : 0f;
                    if (_beat == 0 && m >= throwAt) { _beat = 1; Hit(0.15f); _fx.WeaponHit(WeaponType.Wedge, Middle(0.2f), _dir, 1f, false); GameAudio.Play("wedge_hit", 0.9f); }
                    float f = Time01(m, throwAt, 1f);
                    lift = 4f * 2.6f * f * (1f - f);
                    tilt = new Vector3(-360f * f, 0f, 0f) + new Vector3(0f, 0f, 14f * f);
                    loserAt += _dir * (1.1f * f);
                    break;
                }
                case Move.Press: // a dead lift, a pause at the top, and down
                {
                    float up = Mathf.SmoothStep(0f, 1f, Time01(m, 0.05f, 0.55f));
                    float down = Mathf.Pow(Time01(m, 0.85f, 1f), 2f);
                    lift = 0.95f * up * (1f - down);
                    at += _dir * (0.75f * up); // forks right under it
                    tilt = new Vector3(-22f * up * (1f - down), 0f, Mathf.Sin(_t * 20f) * 1.5f * up);
                    strike = up * (1f - down);
                    if (_beat == 0 && m > 0.05f) { _beat = 1; GameAudio.Play("swing_forks", 0.9f, 0.8f); }
                    if (m > 0.05f && m < 0.55f && ready) { _fxTick = 0.08f; _fx.Steam(at - _dir * 0.6f + Vector3.up * 0.4f, Vector3.up - _dir, 1); _fx.Sparks(Contact - Vector3.up * 0.3f, 3); }
                    break;
                }
                case Move.Inferno: // stands off and torches it until it goes up
                    LoopSound = moving ? "flame_loop" : null;
                    strike = moving ? 1f : 0f;
                    if (moving)
                    {
                        tilt = new Vector3(Mathf.Sin(_t * 40f), 0f, Mathf.Cos(_t * 33f)) * 2.5f * m;
                        if (ready)
                        {
                            _fxTick = 0.035f;
                            _fx.Fire(Tip, _dir * Random.Range(6f, 8.5f) + Random.insideUnitSphere * 0.9f + Vector3.up * 0.4f, 2);
                            if (m > 0.2f) _fx.WeaponGrind(WeaponType.Flamethrower, Middle(0.4f) + Random.insideUnitSphere * 0.4f, _dir);
                            if (++_beat % 6 == 0) { _fx.Smoke(Middle(1f)); _fx.Embers(Middle(0.6f), 2); _fx.LightFlash(Middle(), new Color(1f, 0.55f, 0.2f), 3f, 7f, 0.25f); }
                            if (_beat == 18) _fx.Scorch(Middle(0f), 2f);
                        }
                    }
                    break;
                case Move.Carve: // pushes in and saws down through the middle
                    LoopSound = moving ? "chain_loop" : null;
                    at += _dir * (0.3f * Mathf.SmoothStep(0f, 1f, m));
                    strike = moving ? 0.5f + 0.5f * Mathf.Sin(_t * 18f) : 0f;
                    winnerTilt = new Vector3(Mathf.Sin(_t * 18f) * 6f * m - 4f * m, 0f, Mathf.Sin(_t * 61f) * 1.5f);
                    tilt = new Vector3(0f, 0f, Mathf.Sin(_t * 47f) * 3f * m);
                    if (m > 0.08f && ready) { _fxTick = 0.03f; _fx.WeaponGrind(WeaponType.Chainsaw, Contact, _dir, true); _cam.Shake(0.07f); Scrape("grind_chain"); }
                    break;
                case Move.Shred: // the blade spun up to full speed, the loser caught and spun round on it
                    LoopSound = moving || (after > 0f && after < 0.4f) ? "blade_loop" : null;
                    spin = 1f;
                    at += _dir * (0.18f * Mathf.SmoothStep(0f, 1f, m));
                    loserTurn = 260f * m * m + 120f * Mathf.Clamp01(after * 3f);
                    lift = 0.18f * Mathf.SmoothStep(0f, 1f, m) * (1f - Time01(after, 0f, 0.4f));
                    tilt = new Vector3(0f, 0f, Mathf.Sin(_t * 30f) * 5f * m);
                    if (m > 0.05f && ready) { _fxTick = 0.03f; _fx.WeaponGrind(WeaponType.SpinningBlade, Contact, _dir, true); _cam.Shake(0.08f); Scrape("grind_blade"); }
                    break;
                case Move.Overload: // prongs in, the loser lifted on the current and shaken apart
                {
                    strike = Mathf.Clamp01(m * 6f) - Time01(after, 0.1f, 0.6f);
                    float up = Mathf.SmoothStep(0f, 1f, Time01(m, 0.15f, 0.8f));
                    lift = 0.55f * up * (1f - Time01(after, 0f, 0.3f));
                    if (moving && m > 0.12f)
                    {
                        tilt = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 9f * up;
                        if (ready)
                        {
                            _fxTick = 0.04f;
                            _fx.Bolt(Tip, Middle(0.5f + lift) + Random.insideUnitSphere * 0.6f, 0.12f);
                            _fx.Electric(Middle(0.6f + lift) + Random.insideUnitSphere * 0.6f, 24);
                            if (++_beat % 3 == 1) { _fx.LightFlash(Middle(lift), new Color(0.5f, 0.75f, 1f), 5f, 7f, 0.1f); }
                            if (_beat % 5 == 1) GameAudio.Play("zap", 0.8f, 0.7f + 0.1f * (_beat % 4));
                        }
                    }
                    break;
                }
            }

            _winner.Stage(at, heading, 0f, winnerTilt);
            Pose(windup, strike, spin);
            _loser.Stage(loserAt, _loserHeading + loserTurn, lift, tilt, _dir);

            if (!_broken && _t >= hit) Land();
        }

        /// <summary>Time slows into the hit, freezes on it, and comes back up to speed while the wreck flies apart.</summary>
        void Slowdown(float hit)
        {
            if (NameKey == null) { TimeScale = 1f; return; }
            float slowest = _rating == FinalBlowRating.Perfect ? 0.1f : _rating == FinalBlowRating.Excellent ? 0.16f : 0.24f;
            float freeze = _rating == FinalBlowRating.Perfect ? 0.22f : _rating == FinalBlowRating.Excellent ? 0.16f : 0.1f;
            if (!_broken)
            {
                float k = Time01(_t, hit - 0.28f, hit - 0.08f);
                TimeScale = Mathf.Lerp(1f, slowest, Mathf.SmoothStep(0f, 1f, k));
            }
            else if (_sinceLand < freeze) TimeScale = 0.02f;
            else TimeScale = Mathf.Lerp(0.22f, 1f, Mathf.SmoothStep(0f, 1f, (_sinceLand - freeze) / 1.8f));
        }

        /// <summary>The camera: alongside on the way in, close on the hit, then circling the wreck and pulling back.</summary>
        void Film(float hit, float realDt)
        {
            if (NameKey == null) return;
            var mid = Vector3.Lerp(_winner.transform.position, _loser.transform.position, 0.5f) + Vector3.up * 0.4f;
            if (_t < _approach)
                _cam.Cinematic(mid, _dirYaw + 85f * _side, 22f, 8f);
            else if (!_broken)
            {
                float k = Mathf.SmoothStep(0f, 1f, Time01(_t, _approach, hit));
                _cam.Cinematic(Vector3.Lerp(mid, Contact, k), _dirYaw + Mathf.Lerp(85f, 55f, k) * _side, Mathf.Lerp(22f, 14f, k), Mathf.Lerp(8f, 5.2f, k));
            }
            else
            {
                _orbit += realDt * 20f;
                float k = Mathf.SmoothStep(0f, 1f, _sinceLand / 2.5f);
                _cam.Cinematic(Middle(0.4f), _dirYaw + (55f + _orbit) * _side, Mathf.Lerp(14f, 30f, k), Mathf.Lerp(5.2f, 9f, k));
            }
        }

        static float Slide(float after) => 1.6f * (1f - Mathf.Exp(-after * 5f));

        void Hit(float shake)
        {
            _fx.Dust(Middle(0.1f), 8);
            _cam.Shake(shake);
            _cam.Kick(0.7f);
            _loser.Flash(0.4f);
            GameAudio.Play(WeaponFeel.Of(_weapon).Hit, 0.9f);
        }

        float _scrape;
        void Scrape(string sound)
        {
            _scrape -= 0.03f;
            if (_scrape > 0f) return;
            _scrape = 0.16f;
            GameAudio.Play(sound, 0.6f);
        }

        void Land()
        {
            _broken = true;
            var pos = Middle();
            if (_rating == FinalBlowRating.Missed)
            {
                _fx.Sparks(Contact, 24);
                GameAudio.Play("hit_light", 0.8f);
                _cam.Shake(0.1f);
                return;
            }
            int level = _rating == FinalBlowRating.Perfect ? 3 : _rating == FinalBlowRating.Excellent ? 2 : 1;
            _fx.WeaponHit(_weapon, Contact, _dir, 1f, true);
            _loser.Wreck(level, _dir);
            _fx.BigExplosion(pos, 6 + 5 * level);
            _fx.Dust(Middle(0.1f), 14);
            _fx.Shockwave(pos, 7f + level);
            _fx.LightFlash(pos, new Color(1f, 0.85f, 0.6f), 10f + 3f * level, 12f, 0.5f);
            if (_move == Move.Zap || _move == Move.Overload || level == 3) _fx.Electric(pos, 60);
            if (_move == Move.Overload) _fx.Shockwave(pos, 9f, new Color(0.55f, 0.8f, 1f));
            if (_move == Move.Inferno || level == 3) _fx.Fire(pos, Vector3.up * 3f, _move == Move.Inferno ? 30 : 18);
            if (_move == Move.Inferno) _fx.Scorch(pos, 3f);
            _cam.Shake(0.2f + 0.05f * level);
            _cam.Kick(1f);
            OnLanded?.Invoke();
        }
    }
}
