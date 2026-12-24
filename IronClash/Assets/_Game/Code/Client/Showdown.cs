using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The moment before the Final Blow, while the timing bar runs: the action drops into slow motion behind the bar.
    /// The beaten robot reels, sparking, smoking and shorting out; the winner rolls in on it with its weapon raised; the
    /// camera drops low and circles the two of them while the arena darkens, a drone rises and a heartbeat thumps.
    /// The <see cref="Finisher"/> takes over from where this leaves the robots. Pure show, like the finisher: the
    /// timing bar runs on the simulation's own clock, which never slows.
    /// </summary>
    public sealed class Showdown
    {
        /// <summary>How fast game time runs behind the timing bar.</summary>
        public const float Slow = 0.3f;

        readonly RobotView _winner, _loser;
        readonly Fx _fx;
        readonly CameraRig _cam;
        readonly Vector3 _winnerFrom, _loserAt;
        readonly float _winnerHeading, _loserHeading, _side, _yaw;
        float _t, _real, _tick, _beat = 0.35f;

        public Showdown(RobotView winner, RobotView loser, Fx fx, CameraRig cam, float arenaHalf, IronClash.Core.Combat.ArenaDef arena = null)
        {
            _winner = winner;
            _loser = loser;
            _fx = fx;
            _cam = cam;
            _winnerFrom = winner.transform.position;
            _loserAt = loser.transform.position;
            _winnerHeading = winner.transform.eulerAngles.y;
            _loserHeading = loser.transform.eulerAngles.y;
            var d = _loserAt - _winnerFrom;
            d.y = 0f;
            _yaw = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d).eulerAngles.y : winner.transform.eulerAngles.y;
            _side = Finisher.CameraSide(Vector3.Lerp(_winnerFrom, _loserAt, 0.5f), _yaw, arenaHalf, arena);
            GameAudio.Play("fb_heartbeat", 0.9f);
        }

        /// <param name="dt">Game time (slowed).</param>
        /// <param name="realDt">Real time, for the camera and the heartbeat.</param>
        public void Tick(float dt, float realDt)
        {
            _t += dt;
            _real += realDt;
            _tick -= dt;
            _beat -= realDt;

            // The winner closes in, slowly, turning to face its target, weapon coming up
            var to = _loserAt - _winnerFrom;
            to.y = 0f;
            float gap = _winner.Radius + _loser.Radius + 1.4f;
            float travel = Mathf.Max(0f, to.magnitude - gap);
            var dir = to.sqrMagnitude > 0.01f ? to.normalized : _winner.transform.forward;
            float k = 1f - Mathf.Exp(-_t * 0.9f);
            var at = _winnerFrom + dir * (travel * k);
            float heading = Mathf.LerpAngle(_winnerHeading, _yaw, Mathf.Clamp01(_t * 2.5f));
            _winner.Stage(at, heading, 0f, new Vector3(-3f * k, 0f, 0f));
            _winner.Pose(Mathf.Clamp01(_t * 1.6f) * 0.8f, 0f, 1f);

            // The loser reels: rocking on its wheels, shorting out, smoking
            float rock = Mathf.Sin(_t * 7f) * 6f + Mathf.Sin(_t * 17f) * 2f;
            _loser.Stage(_loserAt, _loserHeading + Mathf.Sin(_t * 3f) * 4f, 0.04f * Mathf.Abs(Mathf.Sin(_t * 9f)), new Vector3(8f + rock * 0.5f, 0f, rock), dir);
            if (_tick <= 0f)
            {
                _tick = 0.12f;
                var body = _loser.transform.position + Vector3.up * 0.7f;
                switch (Random.Range(0, 4))
                {
                    case 0: _fx.Sparks(body + Random.insideUnitSphere * 0.5f, 10); break;
                    case 1: _fx.Electric(body + Random.insideUnitSphere * 0.5f, 12); break;
                    case 2: _fx.Smoke(body + Random.insideUnitSphere * 0.3f); _fx.Embers(body, 2); break;
                    default: _fx.Fire(body + Random.insideUnitSphere * 0.3f, Vector3.up * 1.2f, 1); break;
                }
            }

            // The heartbeat quickens as the bar runs
            if (_beat <= 0f)
            {
                _beat = Mathf.Lerp(0.85f, 0.55f, Mathf.Clamp01(_real / 3f));
                GameAudio.Play("fb_heartbeat", 0.9f);
            }

            // Low and close, circling slowly round the pair
            var mid = Vector3.Lerp(at, _loserAt, 0.5f) + Vector3.up * 0.5f;
            _cam.Cinematic(mid, _yaw + (80f - _real * 9f) * _side, Mathf.Lerp(26f, 18f, Mathf.Clamp01(_real / 3f)), Mathf.Lerp(9f, 7f, Mathf.Clamp01(_real / 3f)));
        }
    }
}
