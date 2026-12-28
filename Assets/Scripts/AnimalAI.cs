using System.Collections.Generic;
using UnityEngine;

namespace Vanlife
{
    /// <summary>Wildlife AI. Passive animals wander and flee. Wolves and bears patrol, chase and attack.</summary>
    public class AnimalAI : MonoBehaviour
    {
        public string Species = "Deer";
        public bool Hostile;
        public float Health = 50f, MaxHealth = 50f;
        public float WalkSpeed = 1.4f, RunSpeed = 4.2f, Damage = 10f;
        public float DetectRange = 8f, AttackRange = 1.9f, FleeRange = 9f;
        public string DisplayName = "Deer";
        public int DropFood = 2;

        CharacterController cc;
        Transform visual;
        AnimalRig rig;
        Vector3 home, wanderTarget, fleeDir;
        float wanderTimer, attackCooldown, fleeTimer, alertTimer, alertBlend;
        bool dead;
        float bobSeed;
        float verticalVel;
        float cycle, moveBlend, grazeBlend;
        float dustTimer, trackDist;
        float trackSide = 1f;
        AnimalAI? prey;                 // a wolf's current quarry
        float preyScanTimer, huntCooldown, predatorTimer;
        Vector3 predatorDir;            // direction straight away from the nearest wolf, bear or boar
        public bool Alive => !dead && Health > 0f;
        public bool IsFleeing => fleeTimer > 0f;
        bool resting, restOverride;
        float restBlend;
        public bool Resting => resting;
        public float RestBlend => restBlend;
        public float VisualOffsetY => visual != null ? visual.localPosition.y : 0f;
        public Transform VisualRoot => visual;
        /// <summary>Wind direction: the same steady wind that slants the rain.</summary>
        public static readonly Vector3 WindDir = new Vector3(0.94f, 0f, 0.33f).normalized;
        /// <summary>Prey notice a player upwind of them from farther away (0.72 upwind, 1.3 downwind, 1 crosswind).</summary>
        public static float ScentFactor(Vector3 animalPos, Vector3 playerPos)
        {
            Vector3 toAnimal = animalPos - playerPos; toAnimal.y = 0f;
            float m = toAnimal.magnitude; if (m < 0.01f) return 1f;
            float along = Vector3.Dot(toAnimal, WindDir) / m;
            return along > 0.35f ? 0.72f : along < -0.35f ? 1.3f : 1f;
        }
        /// <summary>Stop running and settle down (test hook).</summary>
        public void CalmDown() { fleeTimer = 0f; alertTimer = 0f; predatorDir = Vector3.zero; predatorTimer = 0.3f; }
        /// <summary>Force the rest pose on or off (test hook).</summary>
        public void TestRest(bool on) { resting = on; restOverride = on; }
        public AnimalAI? Prey => prey;

        static readonly List<AnimalAI> all = new List<AnimalAI>();
        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDestroy() { all.Remove(this); }

        /// <summary>A loud noise (a gun shot) scares every animal near it into running away.</summary>
        public static void ScareFrom(Vector3 source, float radius)
        {
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null) continue;
                Vector3 d = a.transform.position - source; d.y = 0f;
                if (d.sqrMagnitude <= radius * radius)
                {
                    a.fleeTimer = Mathf.Max(a.fleeTimer, 4.5f);
                    if (d.sqrMagnitude > 0.05f) a.fleeDir = d.normalized;   // run straight away from the noise
                }
            }
        }

        /// <summary>A moving vehicle scares animals near its path into running clear of it.</summary>
        public static void ScareFromTraffic(Vector3 source, float radius, float speed)
        {
            if (speed < 3.2f) return;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null || a.Hostile) continue;
                Vector3 d = a.transform.position - source; d.y = 0f;
                if (d.sqrMagnitude > radius * radius || d.sqrMagnitude < 0.05f) continue;
                a.fleeDir = d.normalized;
                a.fleeTimer = Mathf.Max(a.fleeTimer, 2.2f);
            }
        }

        /// <summary>An alarm call: other animals of the same species near the spot bolt away too.</summary>
        public static void Alarm(Vector3 source, string species, float radius, AnimalAI? except = null)
        {
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null || a == except || a.Hostile || a.dead || a.Species != species) continue;
                Vector3 d = a.transform.position - source; d.y = 0f;
                if (d.sqrMagnitude > radius * radius) continue;
                a.fleeDir = d.sqrMagnitude > 0.05f ? d.normalized : a.transform.forward;
                a.fleeTimer = Mathf.Max(a.fleeTimer, 3.8f);
            }
        }

        public void Initialize(string species, Vector3 position)
        {
            Species = species; transform.position = position; home = position; wanderTarget = position;
            bobSeed = Random.value * 10f;
            switch (species)
            {
                case "Rabbit": Hostile = false; MaxHealth = Health = 16; WalkSpeed = 1.5f; RunSpeed = 5.5f; FleeRange = 8f; DetectRange = 0f; DisplayName = "Rabbit"; DropFood = 1; break;
                case "Deer": Hostile = false; MaxHealth = Health = 48; WalkSpeed = 1.2f; RunSpeed = 6.0f; FleeRange = 13f; DetectRange = 0f; DisplayName = "Deer"; DropFood = 3; break;
                case "Wolf": Hostile = true; MaxHealth = Health = 62; WalkSpeed = 1.8f; RunSpeed = 5.2f; Damage = 9f; DetectRange = 20f; AttackRange = 2.0f; DisplayName = "Wolf"; DropFood = 1; break;
                case "Bear": Hostile = true; MaxHealth = Health = 145; WalkSpeed = 1.3f; RunSpeed = 4.3f; Damage = 22f; DetectRange = 24f; AttackRange = 2.4f; DisplayName = "Bear"; DropFood = 4; break;
                case "Fox": Hostile = false; MaxHealth = Health = 30; WalkSpeed = 1.6f; RunSpeed = 6.4f; FleeRange = 15f; DetectRange = 0f; DisplayName = "Fox"; DropFood = 1; break;
                case "Boar": Hostile = true; MaxHealth = Health = 85; WalkSpeed = 1.4f; RunSpeed = 5.0f; Damage = 16f; DetectRange = 13f; AttackRange = 2.0f; DisplayName = "Boar"; DropFood = 3; break;
            }
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = species == "Rabbit" ? 0.4f : species == "Wolf" ? 0.9f : species == "Deer" ? 1.5f : species == "Fox" ? 0.62f : species == "Boar" ? 0.95f : 1.75f;
            cc.radius = species == "Rabbit" ? 0.2f : species == "Wolf" ? 0.34f : species == "Deer" ? 0.36f : species == "Fox" ? 0.26f : species == "Boar" ? 0.4f : 0.5f;
            cc.center = new Vector3(0, cc.height * 0.5f, 0);
            cc.stepOffset = 0.35f; cc.slopeLimit = 42f;
            gameObject.layer = Layers.Interact;
            var vis = VisualFactory.CreateAnimalVisual(species, transform);
            visual = vis.transform;
            rig = visual.GetComponent<AnimalRig>();
            // Natural variation: size, and about half of the deer are antlerless does.
            float size = species == "Rabbit" || species == "Fox" ? Random.Range(0.92f, 1.08f) : Random.Range(0.94f, 1.06f);
            visual.localScale = Vector3.one * size;
            if (species == "Deer" && Random.value < 0.5f)
                foreach (var tr in visual.GetComponentsInChildren<Transform>(true)) if (tr.name == "Antler") tr.gameObject.SetActive(false);
            wanderTimer = Random.Range(2f, 6f);
            huntCooldown = Random.Range(12f, 60f);
            PickWanderTarget();
        }

        void PickWanderTarget()
        {
            float range = Species == "Wolf" || Species == "Bear" ? 14f : 9f;
            Vector3 centre = home;
            // Herd animals graze together: aim the wander step near the rest of the herd instead of going alone.
            if (!Hostile)
            {
                Vector3 sum = Vector3.zero; int n = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    var a = all[i]; if (a == null || a == this || a.Species != Species || !a.Alive) continue;
                    if ((a.transform.position - transform.position).sqrMagnitude > 18f * 18f) continue;
                    sum += a.transform.position; n++;
                }
                if (n > 0) centre = home + Vector3.ClampMagnitude(sum / n - home, 10f);
            }
            Vector2 p = Random.insideUnitCircle * range;
            wanderTarget = centre + new Vector3(p.x, 0, p.y);
            wanderTimer = Random.Range(4f, 10f);
        }

        void Update()
        {
            if (dead) return;
            var gm = GameManager.I;
            if (gm == null || gm.Player == null || cc == null) return;
            var player = gm.Player;
            Vector3 toPlayer = player.transform.position - transform.position; toPlayer.y = 0;
            float dist = toPlayer.magnitude;
            Vector3 move = Vector3.zero;
            float speed = WalkSpeed;

            alertTimer -= Time.deltaTime;
            if (Hostile && !player.IsDead)
            {
                float detect = DetectRange * (gm.IsNight ? 1.2f : 0.65f);
                // A badly wounded predator backs off instead of fighting to the death.
                if (Health < MaxHealth * 0.3f && fleeTimer <= 0f && dist < 14f)
                {
                    fleeTimer = 3.5f;
                    move = -toPlayer.normalized; speed = RunSpeed;
                }
                else if (dist < detect || fleeTimer > 0f)
                {
                    if (fleeTimer > 0f) fleeTimer -= Time.deltaTime;
                    if (dist > AttackRange * 0.85f)
                    {
                        move = toPlayer.normalized; speed = RunSpeed;
                    }
                    attackCooldown -= Time.deltaTime;
                    if (dist < AttackRange && attackCooldown <= 0f)
                    {
                        attackCooldown = Species == "Bear" ? 1.8f : 1.25f;
                        player.TakeDamage(Damage, Species);
                        gm.Notify($"{DisplayName} attacked you!", 2f);
                    }
                }
                else
                {
                    // No player in sight: a hungry wolf goes hunting.
                    Hunt(ref move, ref speed);
                    if (move.sqrMagnitude < 0.01f) Patrol(ref move, ref speed);
                }
            }
            else if (!Hostile)
            {
                // The wind carries scent: an upwind player is smelled from farther away, a downwind player is noticed late.
                float senseDist = dist * ScentFactor(transform.position, player.transform.position);
                // At night calm prey bed down to rest; daylight or a threat wakes them.
                if (!restOverride)
                {
                    if (gm.IsNight && !resting && fleeTimer <= 0f && alertTimer <= 0f && senseDist > FleeRange) resting = true;
                    else if (!gm.IsNight && resting) resting = false;
                }
                // Prey bolts when a predator (wolf, bear or boar) comes close. Any threat wakes a resting animal.
                predatorTimer -= Time.deltaTime;
                if (predatorTimer <= 0f) { predatorTimer = 0.3f; predatorDir = PredatorDirection(); }
                if (predatorDir.sqrMagnitude > 0.01f && fleeTimer <= 0f)
                {
                    fleeTimer = 2.4f; fleeDir = predatorDir; resting = false;
                    move = fleeDir; speed = RunSpeed;
                }
                else if (senseDist < FleeRange && !player.IsDead && dist > 0.01f)
                {
                    fleeTimer = 3f;
                    fleeDir = -toPlayer.normalized; resting = false;
                    move = fleeDir; speed = RunSpeed;
                }
                else if (fleeTimer > 0f)
                {
                    // Keep running in the flee direction (away from the player, a shot or a vehicle).
                    fleeTimer -= Time.deltaTime; resting = false;
                    move = fleeDir.sqrMagnitude > 0.01f ? fleeDir : DirectionTo(wanderTarget); speed = RunSpeed;
                }
                else if (resting)
                {
                    // Bedded down: stay still with the legs folded under the body.
                    move = Vector3.zero; speed = 0f;
                }
                else if (senseDist < FleeRange * 1.7f && !player.IsDead && alertTimer < 0f && grazeBlend > 0.3f)
                {
                    // Alert: stop grazing, stand still and watch the player before bolting.
                    alertTimer = Random.Range(1.0f, 1.8f);
                    move = Vector3.zero; speed = 0f;
                }
                else if (alertTimer > 0f)
                {
                    move = Vector3.zero; speed = 0f;
                }
                else Patrol(ref move, ref speed);
            }
            alertBlend = Mathf.MoveTowards(alertBlend, alertTimer > 0f && move.sqrMagnitude < 0.01f ? 1f : 0f, Time.deltaTime * 3f);
            // A badly hurt animal limps: it cannot run at full speed.
            if (Health < MaxHealth * 0.45f && speed > WalkSpeed) speed *= 0.84f;

            // Gravity and simple terrain following.
            if (cc.isGrounded && verticalVel < 0) verticalVel = -2f;
            verticalVel -= 18f * Time.deltaTime;
            Vector3 delta = move * speed * Time.deltaTime + Vector3.up * verticalVel * Time.deltaTime;
            if (move.sqrMagnitude > 0.001f)
            {
                // Do not walk into the lake.
                Vector3 ahead = transform.position + move * 1.8f;
                if (WorldBuilder.HeightAt(ahead.x, ahead.z) < WorldBuilder.WaterLevel - 0.2f)
                {
                    PickWanderTarget(); move = Vector3.zero; delta = Vector3.up * verticalVel * Time.deltaTime;
                }
            }
            cc.Move(delta);
            Vector3 pos = transform.position;
            if (Mathf.Abs(pos.x) > 112f || Mathf.Abs(pos.z) > 112f) { cc.enabled = false; transform.position = home; cc.enabled = true; }

            if (move.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(move, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 6f);
            }
            else if (alertBlend > 0.2f && dist > 0.01f)
            {
                // Standing alert: turn the head and body toward the player.
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer.normalized, Vector3.up), Time.deltaTime * 2.6f);
            }
            // Walk cycle, grazing and ear/tail motion.
            float speedNow = move.sqrMagnitude > 0.01f ? speed : 0f;
            Animate(Time.deltaTime, speedNow);
        }

        void Animate(float dt, float speedNow)
        {
            if (visual == null) return;
            if (rig == null) { visual.localPosition = Vector3.zero; return; }
            float sb = rig.Seed;
            float t = Time.time + sb;
            bool rabbit = Species == "Rabbit";
            float stride = rabbit ? 0.4f : Species == "Deer" ? 1.3f : Species == "Wolf" ? 0.95f : Species == "Fox" ? 0.72f : Species == "Boar" ? 0.85f : 1.15f;
            moveBlend = Mathf.MoveTowards(moveBlend, speedNow > 0.15f ? 1f : 0f, dt * 4.5f);
            if (moveBlend > 0.01f) cycle += dt * Mathf.Max(0.6f, speedNow) / stride * Mathf.PI * 2f;
            float run = Mathf.InverseLerp(WalkSpeed * 1.6f, RunSpeed, speedNow);
            float amp = Mathf.Lerp(0.32f, 0.62f, run) * moveBlend;
            float kneeAmp = Mathf.Lerp(0.45f, 0.9f, run) * moveBlend;
            float limp = Health < MaxHealth * 0.45f ? 1f : 0f;   // a hurt animal favours its left legs
            restBlend = Mathf.MoveTowards(restBlend, resting ? 1f : 0f, dt * 1.6f);
            float rest = restBlend;
            // Trot: diagonal pairs move together. A rabbit bounds with both hind legs.
            float[] phase = rabbit ? new[] { 0f, 0f, 1.0f, 1.0f } : new[] { 0f, Mathf.PI, Mathf.PI, 0f };
            for (int i = 0; i < rig.Legs.Length && i < 4; i++)
            {
                if (rig.Legs[i] == null) continue;
                bool badLeg = limp > 0.5f && (i == 0 || i == 2);
                float s = Mathf.Sin(cycle + phase[i]);
                // Resting: the legs fold flat under the body, knees ahead of the chest and shins tucked back out of sight.
                float foldHip = -rest * (i < 2 ? 88f : 80f);
                float foldKnee = rest * (i < 2 ? 165f : 168f);
                rig.Legs[i].localRotation = Quaternion.Euler(foldHip - s * amp * (badLeg ? 0.55f : 1f), 0f, 0f);
                if (rig.Knees[i] != null)
                {
                    float bend = Mathf.Max(0f, Mathf.Sin(cycle + phase[i] + 0.8f)) * kneeAmp * (badLeg ? 0.4f : 1f) + 0.05f * moveBlend;
                    rig.Knees[i].localRotation = Quaternion.Euler(bend + foldKnee, 0f, 0f);
                }
            }
            // Body bounce, pitch and roll follow the stride. The body also leans with the hill under it,
            // and breathes slowly when it stands still.
            float bobAmp = rabbit ? 0.09f : Species == "Bear" ? 0.025f : Species == "Boar" ? 0.03f : 0.035f;
            float bob = (rabbit ? Mathf.Abs(Mathf.Sin(cycle)) : Mathf.Abs(Mathf.Sin(cycle + 0.6f))) * bobAmp * moveBlend;
            float breathe = Mathf.Sin(t * 1.7f) * 0.0045f * (1f - moveBlend) * (1f - alertBlend * 0.5f);
            // Resting lowers the whole body until the belly rests on the ground.
            float restDrop = Species == "Deer" ? 0.56f : Species == "Wolf" ? 0.36f : Species == "Bear" ? 0.51f : Species == "Fox" ? 0.2f : Species == "Boar" ? 0.34f : 0.05f;
            visual.localPosition = new Vector3(0f, bob + breathe - rest * restDrop, 0f);
            Vector3 fwd = transform.forward;
            Vector3 wp = transform.position;
            float aheadH = WorldBuilder.HeightAt(wp.x + fwd.x * 0.7f, wp.z + fwd.z * 0.7f);
            float behindH = WorldBuilder.HeightAt(wp.x - fwd.x * 0.7f, wp.z - fwd.z * 0.7f);
            float slopePitch = -Mathf.Clamp(Mathf.Atan2(aheadH - behindH, 1.4f) * Mathf.Rad2Deg, -24f, 24f);
            visual.localRotation = Quaternion.Euler(
                slopePitch + (rabbit ? Mathf.Sin(cycle) * 5f : Mathf.Sin(cycle * 2f + 0.4f) * 1.8f) * moveBlend,
                0f,
                (rabbit ? 0f : Mathf.Sin(cycle) * 2.2f) * moveBlend + (limp > 0.5f && moveBlend > 0.05f ? Mathf.Sin(cycle) * 2.6f * moveBlend : 0f));
            // Hoof dust and tracks: a running animal kicks up small puffs and leaves prints on the ground as it moves.
            if (moveBlend > 0.2f && speedNow > 0.3f)
            {
                dustTimer -= dt; trackDist += speedNow * dt;
                if (dustTimer <= 0f && run > 0.2f)
                {
                    dustTimer = 0.14f + Random.value * 0.08f;
                    Vector3 back = wp - fwd * 0.35f;
                    PuffFx.Dust(new Vector3(back.x, wp.y + 0.06f, back.z), Species == "Rabbit" ? 0.18f : 0.34f, new Color(0.78f, 0.7f, 0.55f, 0.5f), 0.9f, -fwd * 0.3f + Vector3.up * 0.25f);
                }
                float strideLen = Species == "Rabbit" ? 0.42f : 0.62f;
                if (trackDist >= strideLen)
                {
                    trackDist = 0f; trackSide = -trackSide;
                    Vector3 tp = wp + transform.right * (trackSide * (Species == "Rabbit" ? 0.07f : 0.11f)) - fwd * 0.1f;
                    tp.y = WorldBuilder.HeightAt(tp.x, tp.z) + 0.012f;
                    float psize = Species == "Rabbit" ? 0.1f : (Species == "Deer" || Species == "Boar" || Species == "Bear") ? 0.15f : 0.1f;
                    FootprintFx.Lay(tp, transform.eulerAngles.y, psize, new Color(0.13f, 0.09f, 0.06f, 0.62f));
                }
            }
            // Grazing when calm and idle: a slow cycle lowers the head to the grass.
            float wave = Mathf.Sin(t * 0.42f) * 0.5f + 0.5f;
            float graze = moveBlend < 0.05f && !Hostile && alertBlend < 0.2f && rest < 0.05f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.92f, wave)) : 0f;
            grazeBlend = Mathf.MoveTowards(grazeBlend, graze, dt * 1.5f);

            if (rig.Neck != null)
            {
                float grazeNeck = Species == "Deer" ? 80f : Species == "Rabbit" ? 10f : Species == "Bear" ? 16f : Species == "Boar" ? 34f : Species == "Fox" ? 34f : 24f;
                float neckX = rig.NeckRestEuler.x + Mathf.Sin(t * 0.63f + 0.7f) * 2.5f + Mathf.Sin(cycle * 2f) * 2.5f * moveBlend + grazeBlend * grazeNeck - alertBlend * 12f;
                rig.Neck.localRotation = Quaternion.Euler(neckX, Mathf.Sin(t * 0.37f) * 4f * (1f - grazeBlend), 0f);
            }
            if (rig.Head != null)
            {
                float grazeHead = Species == "Deer" ? -64f : Species == "Rabbit" ? -6f : Species == "Bear" ? -14f : Species == "Boar" ? -30f : Species == "Fox" ? -32f : -20f;
                float headX = rig.HeadRestEuler.x - Mathf.Sin(cycle * 2f + 0.3f) * 2f * moveBlend + grazeBlend * grazeHead + Mathf.Sin(t * 0.9f) * 1.5f * (1f - moveBlend) - alertBlend * 6f;
                float lookYaw = Mathf.Sin(t * 0.31f) * 10f * (1f - moveBlend) * (1f - grazeBlend) * (1f - alertBlend);
                rig.Head.localRotation = Quaternion.Euler(headX, lookYaw, 0f);
            }
            if (rig.Jaw != null)
                rig.Jaw.localRotation = Quaternion.Euler(Mathf.Sin(t * 6.5f) * 7f * grazeBlend, 0f, 0f);
            if (rig.Tail != null)
            {
                float sway = Species == "Wolf" ? 16f : Species == "Fox" ? 20f : Species == "Deer" ? 10f : Species == "Rabbit" ? 6f : Species == "Boar" ? 5f : 4f;
                float wag = Mathf.Sin(t * (Species == "Wolf" ? 2.6f : Species == "Fox" ? 2.9f : 1.8f)) * sway * (0.35f + 0.65f * moveBlend);
                // A running deer raises its white flag tail, so the herd can follow it.
                float flag = Species == "Deer" ? run * 34f * moveBlend : 0f;
                rig.Tail.localRotation = Quaternion.Euler(rig.TailRestEuler.x + Mathf.Sin(cycle * 2f) * 4f * moveBlend + flag, rig.TailRestEuler.y + wag, rig.TailRestEuler.z);
            }
            float twitch = Mathf.Max(0f, Mathf.Sin(t * 2.7f + sb)) * Mathf.Max(0f, Mathf.Sin(t * 9.3f)) * 14f;
            if (rig.EarL != null) rig.EarL.localRotation = Quaternion.Euler(rig.EarLRestEuler.x - twitch * 0.6f, rig.EarLRestEuler.y, rig.EarLRestEuler.z - twitch);
            if (rig.EarR != null) rig.EarR.localRotation = Quaternion.Euler(rig.EarRRestEuler.x - twitch * 0.3f, rig.EarRRestEuler.y, rig.EarRRestEuler.z + twitch * 0.8f);
        }

        Vector3 DirectionTo(Vector3 target)
        {
            Vector3 d = target - transform.position; d.y = 0;
            return d.sqrMagnitude < 0.05f ? Vector3.zero : d.normalized;
        }

        void Patrol(ref Vector3 move, ref float speed)
        {
            wanderTimer -= Time.deltaTime;
            Vector3 d = DirectionTo(wanderTarget);
            if (wanderTimer <= 0f || d.sqrMagnitude < 0.01f) { PickWanderTarget(); d = DirectionTo(wanderTarget); }
            move = d; speed = WalkSpeed;
        }

        /// <summary>Direction straight away from the nearest living predator (wolf, bear or boar) that is close by.</summary>
        Vector3 PredatorDirection()
        {
            Vector3 best = Vector3.zero; float bestD = FleeRange * 1.15f;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null || a == this || !a.Hostile || !a.Alive) continue;
                Vector3 d = transform.position - a.transform.position; d.y = 0f;
                float m = d.magnitude;
                if (m < bestD && m > 0.05f) { bestD = m; best = d / m; }
            }
            return best;
        }

        /// <summary>Wolves hunt: with no player in sight a wolf stalks the nearest deer, rabbit or fox within 22 m, chases it
        /// and bites it when close. After a kill it rests for a while before it hunts again.</summary>
        void Hunt(ref Vector3 move, ref float speed)
        {
            if (Species != "Wolf") { prey = null; return; }
            if (huntCooldown > 0f) huntCooldown -= Time.deltaTime;
            preyScanTimer -= Time.deltaTime;
            if (prey != null && (prey == this || !prey.Alive || Vector3.Distance(prey.transform.position, transform.position) > 36f)) prey = null;
            if (prey == null && preyScanTimer <= 0f)
            {
                preyScanTimer = 0.7f;
                if (huntCooldown <= 0f)
                {
                    float best = 22f;
                    for (int i = 0; i < all.Count; i++)
                    {
                        var a = all[i];
                        if (a == null || a == this || a.Hostile || !a.Alive || a.Species == "Wolf") continue;
                        float d = Vector3.Distance(a.transform.position, transform.position);
                        if (d < best) { best = d; prey = a; }
                    }
                }
            }
            if (prey == null) return;
            Vector3 to = prey.transform.position - transform.position; to.y = 0f;
            float dp = to.magnitude;
            if (to.sqrMagnitude > 0.01f) move = to.normalized;
            // In a short chase a wolf runs a little faster than a rabbit or a deer, so it can catch its quarry.
            speed = RunSpeed * (dp < 12f ? 1.3f : 1.15f);
            attackCooldown -= Time.deltaTime;
            if (dp < AttackRange && attackCooldown <= 0f)
            {
                attackCooldown = 1.1f;
                bool wasAlive = prey.Alive;
                prey.DamageFrom(15f, transform.position);
                if (wasAlive && !prey.Alive) { huntCooldown = 180f + Random.Range(0f, 90f); prey = null; }
            }
        }

        /// <summary>Lets the self test start a wolf hunt at once, without waiting for its rest timer.</summary>
        public void BeginHuntNow() { huntCooldown = 0f; preyScanTimer = 0f; predatorTimer = 0f; }

        /// <summary>Called by the player's axe or the self test.</summary>
        public void DamageFrom(float amount, Vector3 from)
        {
            if (dead) return;
            Health -= amount;
            // A visible blood burst shows the hit.
            AssetLibrary.EnsureReady();
            DebrisFx.Burst(transform.position + Vector3.up * (Species == "Rabbit" ? 0.3f : 0.85f), AssetLibrary.AccentRed, 5, 0.05f, 1.6f);
            if (Hostile) fleeTimer = Mathf.Max(fleeTimer, 2.2f);
            else
            {
                fleeTimer = 4f; Vector3 awayDir = transform.position - from; awayDir.y = 0; fleeDir = awayDir.sqrMagnitude > 0.01f ? awayDir.normalized : Vector3.zero;
                Alarm(transform.position, Species, 24f, this);       // the rest of the herd bolts too
            }
            Vector3 away = transform.position - from; away.y = 0;
            if (away.sqrMagnitude > 0.01f && cc != null && cc.enabled) cc.Move(away.normalized * 0.45f + Vector3.up * 0.05f);
            if (Health <= 0f) Die();
        }

        /// <summary>Meat, hide and bone the player can take from the carcass of this species.</summary>
        public List<InvSlot> CorpseLoot()
        {
            var list = new List<InvSlot>();
            switch (Species)
            {
                case "Rabbit": list.Add(new InvSlot(ItemId.RawMeat, 1)); list.Add(new InvSlot(ItemId.Hide, 1)); break;
                case "Deer": list.Add(new InvSlot(ItemId.RawMeat, 3)); list.Add(new InvSlot(ItemId.Hide, 1)); list.Add(new InvSlot(ItemId.Bone, 1)); break;
                case "Wolf": list.Add(new InvSlot(ItemId.RawMeat, 1)); list.Add(new InvSlot(ItemId.Hide, 1)); list.Add(new InvSlot(ItemId.Bone, 1)); break;
                case "Fox": list.Add(new InvSlot(ItemId.RawMeat, 1)); list.Add(new InvSlot(ItemId.Hide, 1)); list.Add(new InvSlot(ItemId.Bone, 1)); break;
                case "Boar": list.Add(new InvSlot(ItemId.RawMeat, 3)); list.Add(new InvSlot(ItemId.Hide, 1)); list.Add(new InvSlot(ItemId.Bone, 1)); break;
                default: list.Add(new InvSlot(ItemId.RawMeat, 3)); list.Add(new InvSlot(ItemId.Hide, 2)); list.Add(new InvSlot(ItemId.Bone, 1)); break;   // Bear
            }
            return list;
        }

        void Die()
        {
            dead = true;
            var gm = GameManager.I;
            if (cc != null) Destroy(cc);
            cc = null;
            // The carcass stays in the world. Its component plays the fall, then the player walks up and
            // presses [E] to take meat, hide and bone.
            float len = Species == "Rabbit" ? 0.4f : Species == "Fox" ? 0.85f : Species == "Wolf" ? 1.15f : Species == "Boar" ? 1.3f : 1.5f;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.24f, 0f);
            box.size = new Vector3(len * 0.62f, 0.48f, len);
            var corpse = gameObject.AddComponent<AnimalCorpse>();
            corpse.Setup(Species, DisplayName, CorpseLoot(), visual, rig);
            if (!Hostile) Alarm(transform.position, Species, 26f, this);
            if (gm != null) gm.Notify(DisplayName + " is down. Walk up and press [E] to butcher it.");
            Destroy(this);
        }
    }

    /// <summary>Carcass of a dead animal. The player takes meat, hide and bone from it with [E].</summary>
    public class AnimalCorpse : InteractableBase
    {
        public string Species = "Deer";
        public string DisplayName = "Deer";
        readonly List<InvSlot> loot = new List<InvSlot>();
        Transform visual; AnimalRig rig; float fallT;

        public void Setup(string species, string displayName, List<InvSlot> items, Transform bodyVisual = null!, AnimalRig bodyRig = null!)
        {
            Species = species; DisplayName = displayName; loot.Clear();
            foreach (var s in items) loot.Add(s);
            visual = bodyVisual; rig = bodyRig;
            Destroy(gameObject, 420f);   // the carcass rots away after seven minutes
        }

        void Update()
        {
            // The body drops onto its side with a small bounce, the legs fold and the neck goes limp.
            if (visual == null || fallT >= 1f) return;
            fallT = Mathf.Min(1f, fallT + Time.deltaTime / 0.65f);
            float k = Mathf.SmoothStep(0f, 1f, fallT);
            float bounce = 1f + Mathf.Sin(Mathf.Clamp01(fallT) * Mathf.PI) * 0.07f;
            visual.localRotation = Quaternion.Euler(0f, 0f, 88f * k * bounce);
            visual.localPosition = new Vector3(0f, 0.16f * k, 0f);
            if (rig != null)
            {
                for (int i = 0; i < rig.Legs.Length; i++)
                    if (rig.Legs[i] != null) rig.Legs[i].localRotation = Quaternion.Slerp(rig.Legs[i].localRotation, Quaternion.Euler(i < 2 ? -18f : 20f, 0f, 0f), k);
                if (rig.Neck != null) rig.Neck.localRotation = Quaternion.Slerp(rig.Neck.localRotation, Quaternion.Euler(rig.NeckRestEuler.x + 26f, 0f, 0f), k);
            }
        }

        public int Remaining()
        {
            int n = 0;
            for (int i = 0; i < loot.Count; i++) if (loot[i].count > 0) n += loot[i].count;
            return n;
        }

        public override string Prompt(PlayerController p)
        {
            int n = Remaining();
            return n > 0 ? $"[E] Butcher {DisplayName} ({n} left)" : $"{DisplayName} carcass (nothing left)";
        }

        public override void Interact(PlayerController p)
        {
            if (p == null) return;
            var inv = p.Inventory;
            if (inv == null) return;
            if (Remaining() <= 0)
            {
                if (GameManager.I != null) GameManager.I.Notify($"There is nothing left to take from the {DisplayName}.", 2.5f);
                return;
            }
            for (int i = 0; i < loot.Count; i++)
            {
                if (loot[i].count <= 0) continue;
                int added = inv.Add(loot[i].item, 1);
                if (added <= 0) { if (GameManager.I != null) GameManager.I.Notify("Your backpack is full."); return; }
                loot[i] = new InvSlot(loot[i].item, loot[i].count - 1);
                int left = Remaining();
                if (GameManager.I != null) GameManager.I.Notify($"+1 {ItemCatalog.Get(loot[i].item).Name} from the {DisplayName}" + (left > 0 ? $" ({left} left)." : "."));
                return;
            }
        }
    }

    /// <summary>Moving parts of an animal model (see VisualFactory.CreateAnimalVisual).</summary>
    public class AnimalRig : MonoBehaviour
    {
        public string Species = "Deer";
        public float Seed;
        public Transform Neck, Head, Jaw, Tail, EarL, EarR;
        public Transform[] Legs = new Transform[0];
        public Transform[] Knees = new Transform[0];
        public Vector3 NeckRestEuler, HeadRestEuler, TailRestEuler, EarLRestEuler, EarRRestEuler;
    }
}
