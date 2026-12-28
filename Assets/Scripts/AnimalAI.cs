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
        float dustTimer, trackDist, callTimer, stalkBlend;
        float trackSide = 1f;
        bool stalking;
        int lastBeat = -99999;
        /// <summary>How far the animal is in its stalking crouch (0 standing, 1 crouched low).</summary>
        public float Stalk => stalkBlend;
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
        /// <summary>Sight: a player in front of an animal is noticed sooner than one behind it (1.0 in front and beside,
        /// 0.72 behind). Close by (under 14 m) the animal notices you from any side.</summary>
        public static float SightFactor(Vector3 animalPos, Vector3 animalForward, Vector3 targetPos)
        {
            Vector3 to = targetPos - animalPos; to.y = 0f;
            float m = to.magnitude; if (m < 0.01f || m < 14f) return 1f;
            Vector3 fwd = new Vector3(animalForward.x, 0f, animalForward.z);
            if (fwd.sqrMagnitude < 0.001f) return 1f;
            return Vector3.Dot(to, fwd.normalized) / m < -0.4f ? 0.72f : 1f;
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
            callTimer = Random.Range(5f, 16f);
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
            stalking = false;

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
                // The wind carries scent (an upwind player is smelled from farther away) and sight: a player behind the
                // animal is noticed later than one in front of it.
                float senseDist = dist * ScentFactor(transform.position, player.transform.position) * SightFactor(transform.position, transform.forward, player.transform.position);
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
                    AnimalVoice.AlertCall(Species, transform.position + Vector3.up * 0.8f);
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
            // Now and then a calm animal gives its call: a wolf howls, a deer barks, a fox screams, a boar grunts, a bear growls.
            callTimer -= Time.deltaTime;
            if (callTimer <= 0f)
            {
                callTimer = Random.Range(Species == "Wolf" ? 22f : 14f, Species == "Wolf" ? 60f : 40f);
                if (!resting && fleeTimer <= 0f && alertTimer <= 0f && move.sqrMagnitude < 0.01f && !(Species == "Wolf" && !gm.IsNight && Random.value < 0.6f))
                    AnimalVoice.Call(Species, transform.position + Vector3.up * 0.8f);
            }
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
            // Gait: at a walk the four legs land one after the other in a four-beat lateral sequence (left hind, left fore,
            // right hind, right fore). At speed a wolf and a fox trot on diagonal pairs, deer, boar and bear gallop in a
            // bounding leap with the front pair together and the hind pair together, and a rabbit always bounds.
            float runB = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.55f, run));
            bool trotter = Species == "Wolf" || Species == "Fox";
            float pFL = rabbit ? 0f : Mathf.Lerp(Mathf.PI * 0.5f, 0f, runB);
            float pFR = rabbit ? 0f : Mathf.Lerp(Mathf.PI * 1.5f, trotter ? Mathf.PI : 0.5f, runB);
            float pRL = Mathf.Lerp(0f, Mathf.PI, runB);
            float pRR = rabbit ? Mathf.PI : Mathf.Lerp(Mathf.PI, trotter ? 0f : Mathf.PI + 0.5f, runB);
            for (int i = 0; i < rig.Legs.Length && i < 4; i++)
            {
                if (rig.Legs[i] == null) continue;
                bool badLeg = limp > 0.5f && (i == 0 || i == 2);
                float ph = i == 0 ? pFL : i == 1 ? pFR : i == 2 ? pRL : pRR;
                float s = Mathf.Sin(cycle + ph);
                // Resting: the legs fold flat under the body, knees ahead of the chest and shins tucked back out of sight.
                float foldHip = -rest * (i < 2 ? 88f : 80f);
                float foldKnee = rest * (i < 2 ? 165f : 168f);
                rig.Legs[i].localRotation = Quaternion.Euler(foldHip - s * amp * (badLeg ? 0.55f : 1f), 0f, 0f);
                if (rig.Knees[i] != null)
                {
                    float bend = Mathf.Max(0f, Mathf.Sin(cycle + ph + 0.8f)) * kneeAmp * (badLeg ? 0.4f : 1f) + 0.05f * moveBlend;
                    rig.Knees[i].localRotation = Quaternion.Euler(bend + foldKnee, 0f, 0f);
                }
            }
            // Body bounce, pitch and roll follow the stride. The body also leans with the hill under it,
            // and breathes slowly when it stands still.
            float bobAmp = rabbit ? 0.09f : Species == "Bear" ? 0.025f : Species == "Boar" ? 0.03f : 0.035f;
            float bob = (rabbit ? Mathf.Abs(Mathf.Sin(cycle)) : Mathf.Abs(Mathf.Sin(cycle + 0.6f))) * bobAmp * moveBlend;
            float breathe = Mathf.Sin(t * 1.7f) * 0.0045f * (1f - moveBlend) * (1f - alertBlend * 0.5f);
            // Resting lowers the whole body until the belly rests on the ground. A stalking wolf crouches low as it creeps up on its prey.
            float restDrop = Species == "Deer" ? 0.56f : Species == "Wolf" ? 0.36f : Species == "Bear" ? 0.51f : Species == "Fox" ? 0.2f : Species == "Boar" ? 0.34f : 0.05f;
            stalkBlend = Mathf.MoveTowards(stalkBlend, stalking ? 1f : 0f, dt * 2.2f);
            float stalk = stalkBlend;
            float stalkDrop = Species == "Wolf" ? 0.07f : Species == "Fox" ? 0.04f : 0f;
            visual.localPosition = new Vector3(0f, bob + breathe - rest * restDrop - stalk * stalkDrop, 0f);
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
                // Footfalls: one beat for each leg plant, a hard hoof click for hoofed animals and a soft thud for paws.
                int beat = Mathf.FloorToInt(cycle / (Mathf.PI * 0.5f));
                if (beat != lastBeat)
                {
                    lastBeat = beat;
                    AnimalVoice.Step(Species, new Vector3(wp.x, wp.y + 0.05f, wp.z), Mathf.Lerp(0.1f, 0.3f, run));
                }
            }
            else lastBeat = -99999;
            // Grazing when calm and idle: a slow cycle lowers the head to the grass.
            float wave = Mathf.Sin(t * 0.42f) * 0.5f + 0.5f;
            float graze = moveBlend < 0.05f && !Hostile && alertBlend < 0.2f && rest < 0.05f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.92f, wave)) : 0f;
            grazeBlend = Mathf.MoveTowards(grazeBlend, graze, dt * 1.5f);

            if (rig.Neck != null)
            {
                float grazeNeck = Species == "Deer" ? 80f : Species == "Rabbit" ? 10f : Species == "Bear" ? 16f : Species == "Boar" ? 34f : Species == "Fox" ? 34f : 24f;
                float neckX = rig.NeckRestEuler.x + Mathf.Sin(t * 0.63f + 0.7f) * 2.5f + Mathf.Sin(cycle * 2f) * 2.5f * moveBlend + grazeBlend * grazeNeck - alertBlend * 12f - stalk * 30f;
                rig.Neck.localRotation = Quaternion.Euler(neckX, Mathf.Sin(t * 0.37f) * 4f * (1f - grazeBlend), 0f);
            }
            if (rig.Head != null)
            {
                float grazeHead = Species == "Deer" ? -64f : Species == "Rabbit" ? -6f : Species == "Bear" ? -14f : Species == "Boar" ? -30f : Species == "Fox" ? -32f : -20f;
                float headX = rig.HeadRestEuler.x - Mathf.Sin(cycle * 2f + 0.3f) * 2f * moveBlend + grazeBlend * grazeHead + Mathf.Sin(t * 0.9f) * 1.5f * (1f - moveBlend) - alertBlend * 6f + stalk * 26f;
                float lookYaw = Mathf.Sin(t * 0.31f) * 10f * (1f - moveBlend) * (1f - grazeBlend) * (1f - alertBlend);
                rig.Head.localRotation = Quaternion.Euler(headX, lookYaw, 0f);
            }
            if (rig.Jaw != null)
                rig.Jaw.localRotation = Quaternion.Euler(Mathf.Sin(t * 6.5f) * 7f * grazeBlend, 0f, 0f);
            if (rig.Tail != null)
            {
                float sway = Species == "Wolf" ? 16f : Species == "Fox" ? 20f : Species == "Deer" ? 10f : Species == "Rabbit" ? 6f : Species == "Boar" ? 5f : 4f;
                float wag = Mathf.Sin(t * (Species == "Wolf" ? 2.6f : Species == "Fox" ? 2.9f : 1.8f)) * sway * (0.35f + 0.65f * moveBlend);
                // Fly swish: grazing animals flick the tail while they stand with the head down.
                if (Species == "Deer" || Species == "Boar" || Species == "Bear" || Species == "Fox") wag += Mathf.Sin(t * 5.3f) * 15f * grazeBlend;
                // A deer raises its white flag tail when it is alarmed and when it runs, so the herd can follow it.
                float flag = Species == "Deer" ? run * 34f * moveBlend + alertBlend * 34f * (1f - rest) : 0f;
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
                // A crouched, stalking wolf is hard to notice: the prey only spots it when it is close.
                float lim = Mathf.Min(bestD, a.Stalk > 0.5f ? FleeRange * 0.55f : FleeRange * 1.15f);
                if (m < lim && m > 0.05f) { bestD = m; best = d / m; }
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
            // Stalk and rush: far from its quarry the wolf creeps forward in a low crouch, then sprints in a short chase
            // a little faster than a rabbit or a deer, so it can catch them.
            stalking = dp > 12f;
            speed = stalking ? WalkSpeed * 1.3f : RunSpeed * (dp < 12f ? 1.3f : 1.15f);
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
            AnimalVoice.PainCall(Species, transform.position + Vector3.up * 0.8f);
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

    /// <summary>
    /// Animal voices and footfalls, made in code from simple tone and noise waves, so the project needs no audio files.
    /// Each species has its own call (wolf howl, deer bark, bear growl, fox scream, boar grunt, rabbit squeal), an alarm
    /// sound and a pain sound, and a footfall sound for each leg beat.
    /// </summary>
    public static class AnimalVoice
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static int next;
        /// <summary>Number of voices and footfalls played so far (test hook).</summary>
        public static int Played { get; private set; }
        /// <summary>True while any pooled voice source is still sounding (test hook).</summary>
        public static bool AnyPlaying
        {
            get { for (int i = 0; i < pool.Count; i++) if (pool[i] != null && pool[i].isPlaying) return true; return false; }
        }

        static float N(float x) => Mathf.PerlinNoise(x, 0.37f) * 2f - 1f;
        // A tone that glides from f0 to f1 over its length.
        static float Sweep(float f0, float f1, float t, float dur) => Mathf.Sin(Mathf.PI * 2f * (f0 * t + (f1 - f0) * t * t / (2f * dur)));
        // Attack and release envelope.
        static float Env(float t, float dur, float atk, float rel) => Mathf.Clamp01(t / atk) * Mathf.Clamp01((dur - t) / rel);

        static AudioClip Build(string key)
        {
            switch (key)
            {
                case "wolf_howl":
                {
                    // A long rising howl with a slow waver and a soft second voice.
                    const float d = 1.9f;
                    return Make(key, d, t =>
                    {
                        float e = Env(t, d, 0.28f, 0.6f);
                        float vib = 0.5f * Mathf.Sin(Mathf.PI * 2f * 5.2f * t);
                        float s = Mathf.Sin(Mathf.PI * 2f * (185f * t + (315f - 185f) * t * t / (2f * d)) + vib) * 0.7f
                                + Mathf.Sin(Mathf.PI * 2f * (370f * t + (630f - 370f) * t * t / (2f * d)) + vib * 2f) * 0.22f;
                        return s * e * 0.6f;
                    });
                }
                case "wolf_snarl":
                {
                    const float d = 0.4f;
                    return Make(key, d, t => (Sweep(100f, 68f, t, d) * 0.6f + N(t * 95f) * 0.4f * (0.6f + 0.4f * Mathf.Sin(Mathf.PI * 2f * 27f * t))) * Env(t, d, 0.03f, 0.2f) * 0.65f);
                }
                case "deer_bark":
                {
                    const float d = 0.22f;
                    return Make(key, d, t => (Sweep(215f, 95f, t, d) + N(t * 150f) * 0.5f) * Env(t, d, 0.015f, 0.13f) * 0.7f);
                }
                case "deer_snort":
                {
                    // A sharp nose snort through the nostrils.
                    const float d = 0.32f;
                    return Make(key, d, t => N(t * 72f) * (0.55f + 0.45f * Mathf.Sin(Mathf.PI * 2f * 40f * t)) * Env(t, d, 0.02f, 0.2f) * 0.7f);
                }
                case "bear_growl":
                {
                    const float d = 1.2f;
                    return Make(key, d, t => (Sweep(68f, 48f, t, d) + N(t * 42f) * 0.55f) * (0.62f + 0.38f * Mathf.Sin(Mathf.PI * 2f * 19f * t)) * Env(t, d, 0.12f, 0.45f) * 0.8f);
                }
                case "fox_scream":
                {
                    const float d = 0.5f;
                    return Make(key, d, t =>
                    {
                        float s = Sweep(800f, 1300f, t, d) * 0.6f + Sweep(1600f, 2600f, t, d) * 0.2f + N(t * 130f) * 0.15f;
                        return s * Env(t, d, 0.025f, 0.22f) * 0.55f;
                    });
                }
                case "boar_grunt":
                {
                    // Three short grunts in a row.
                    const float d = 0.56f;
                    return Make(key, d, t =>
                    {
                        float p = t % 0.18f;
                        if (p > 0.12f) return 0f;
                        return (Sweep(138f, 92f, p, 0.12f) + N(t * 115f) * 0.45f) * Env(p, 0.12f, 0.012f, 0.055f) * 0.7f;
                    });
                }
                case "rabbit_squeal":
                {
                    const float d = 0.3f;
                    return Make(key, d, t => (Sweep(1050f, 1500f, t, d) + Sweep(2100f, 3000f, t, d) * 0.3f) * Env(t, d, 0.02f, 0.13f) * 0.5f);
                }
                case "hoof":
                    return Make(key, 0.1f, t => (Mathf.Sin(Mathf.PI * 2f * 88f * t) * 0.7f + N(t * 230f) * 0.5f) * Mathf.Exp(-t * 38f) * 0.6f);
                case "paw":
                    return Make(key, 0.09f, t => (Mathf.Sin(Mathf.PI * 2f * 58f * t) * 0.5f + N(t * 180f) * 0.25f) * Mathf.Exp(-t * 46f) * 0.45f);
                case "thump":
                    return Make(key, 0.14f, t => (Mathf.Sin(Mathf.PI * 2f * 52f * t) * 0.8f + N(t * 120f) * 0.2f) * Mathf.Exp(-t * 30f) * 0.6f);
            }
            return null!;
        }

        static AudioClip Make(string key, float seconds, System.Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(key, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip? Clip(string key)
        {
            if (clips.TryGetValue(key, out var c) && c != null) return c;
            c = Build(key);
            if (c != null) clips[key] = c;
            return c;
        }

        static string VoiceKey(string species)
        {
            switch (species)
            {
                case "Wolf": return "wolf_howl";
                case "Bear": return "bear_growl";
                case "Fox": return "fox_scream";
                case "Boar": return "boar_grunt";
                case "Rabbit": return "rabbit_squeal";
                default: return "deer_bark";
            }
        }

        /// <summary>True when the species has a voice clip (test hook).</summary>
        public static bool HasVoice(string species) => Clip(VoiceKey(species)) != null;

        static void EnsurePool()
        {
            if (pool.Count > 0) return;
            var root = new GameObject("AnimalVoices");
            UnityEngine.Object.DontDestroyOnLoad(root);
            for (int i = 0; i < 12; i++)
            {
                var go = new GameObject("Voice" + i); go.transform.SetParent(root.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 2f; s.maxDistance = 50f; s.dopplerLevel = 0f;
                pool.Add(s);
            }
        }

        /// <summary>Plays one clip in the world at a position. Volume and audible range depend on the call.</summary>
        public static void Play(string key, Vector3 pos, float volume = 0.5f, float maxDist = 50f)
        {
            var clip = Clip(key); if (clip == null) return;
            EnsurePool();
            if (pool.Count == 0) return;
            next = (next + 1) % pool.Count;
            var s = pool[next]; if (s == null) return;
            s.transform.position = pos; s.clip = clip; s.volume = volume; s.maxDistance = maxDist;
            s.Play();
            Played++;
        }

        /// <summary>The calm call of a species: wolf howl, deer bark, bear growl, fox scream, boar grunt or rabbit squeal.</summary>
        public static void Call(string species, Vector3 pos, float volume = 0.5f)
        {
            switch (species)
            {
                case "Wolf": Play("wolf_howl", pos, volume, 95f); break;
                case "Deer": Play("deer_bark", pos, volume * 0.9f, 55f); break;
                case "Bear": Play("bear_growl", pos, volume, 50f); break;
                case "Fox": Play("fox_scream", pos, volume * 0.8f, 60f); break;
                case "Boar": Play("boar_grunt", pos, volume, 42f); break;
                case "Rabbit": Play("rabbit_squeal", pos, volume * 0.7f, 28f); break;
            }
        }

        /// <summary>The sound an animal makes when it notices a threat: a deer snorts, a rabbit thumps the ground.</summary>
        public static void AlertCall(string species, Vector3 pos)
        {
            switch (species)
            {
                case "Deer": Play("deer_snort", pos, 0.5f, 40f); break;
                case "Boar": Play("boar_grunt", pos, 0.45f, 35f); break;
                case "Rabbit": Play("thump", pos, 0.6f, 22f); break;
                case "Fox": Play("fox_scream", pos, 0.3f, 45f); break;
                case "Bear": Play("bear_growl", pos, 0.55f, 45f); break;
                case "Wolf": Play("wolf_snarl", pos, 0.45f, 35f); break;
            }
        }

        /// <summary>The sound an animal makes when it is hurt.</summary>
        public static void PainCall(string species, Vector3 pos)
        {
            switch (species)
            {
                case "Wolf": Play("wolf_snarl", pos, 0.55f, 40f); break;
                case "Bear": Play("bear_growl", pos, 0.7f, 45f); break;
                case "Fox": Play("fox_scream", pos, 0.55f, 45f); break;
                case "Boar": Play("boar_grunt", pos, 0.6f, 38f); break;
                case "Rabbit": Play("rabbit_squeal", pos, 0.6f, 26f); break;
                default: Play("deer_bark", pos, 0.6f, 45f); break;
            }
        }

        /// <summary>A footfall: hoof click for deer, boar and bear, soft paw thud for wolf and fox, a thump for a rabbit.</summary>
        public static void Step(string species, Vector3 pos, float volume)
        {
            if (species == "Rabbit") Play("thump", pos, volume * 1.3f, 16f);
            else if (species == "Wolf" || species == "Fox") Play("paw", pos, volume, 26f);
            else Play("hoof", pos, volume, 34f);
        }
    }
}
