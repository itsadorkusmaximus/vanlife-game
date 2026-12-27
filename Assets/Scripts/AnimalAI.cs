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
        Vector3 home, wanderTarget;
        float wanderTimer, attackCooldown, fleeTimer;
        bool dead;
        float bobSeed;
        float verticalVel;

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
            }
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = species == "Rabbit" ? 0.4f : species == "Wolf" ? 0.9f : species == "Deer" ? 1.5f : 1.75f;
            cc.radius = species == "Rabbit" ? 0.2f : species == "Wolf" ? 0.34f : species == "Deer" ? 0.36f : 0.5f;
            cc.center = new Vector3(0, cc.height * 0.5f, 0);
            cc.stepOffset = 0.35f; cc.slopeLimit = 42f;
            gameObject.layer = Layers.Interact;
            var vis = VisualFactory.CreateAnimalVisual(species, transform);
            visual = vis.transform;
            wanderTimer = Random.Range(2f, 6f);
            PickWanderTarget();
        }

        void PickWanderTarget()
        {
            Vector2 p = Random.insideUnitCircle * (Species == "Wolf" || Species == "Bear" ? 14f : 9f);
            wanderTarget = home + new Vector3(p.x, 0, p.y);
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

            if (Hostile && !player.IsDead)
            {
                float detect = DetectRange * (gm.IsNight ? 1.2f : 0.65f);
                if (dist < detect || fleeTimer > 0f)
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
                else Patrol(ref move, ref speed);
            }
            else if (!Hostile)
            {
                if (dist < FleeRange && !player.IsDead)
                {
                    fleeTimer = 3f;
                    move = -toPlayer.normalized; speed = RunSpeed;
                }
                else if (fleeTimer > 0f)
                {
                    fleeTimer -= Time.deltaTime; move = DirectionTo(wanderTarget); speed = RunSpeed;
                }
                else Patrol(ref move, ref speed);
            }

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
            // light gait animation
            float speedNow = move.sqrMagnitude > 0.01f ? speed : 0f;
            if (visual != null)
            {
                float amp = Species == "Rabbit" ? 0.06f : Species == "Bear" ? 0.035f : 0.045f;
                visual.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(Time.time * (3f + speedNow * 1.7f) + bobSeed)) * amp * (speedNow > 0.1f ? 1f : 0.15f), 0);
                visual.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 9f + bobSeed) * (speedNow > 4f ? 2.5f : 0.5f), 0, 0);
            }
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

        /// <summary>Called by the player's axe or the self test.</summary>
        public void DamageFrom(float amount, Vector3 from)
        {
            if (dead) return;
            Health -= amount;
            if (Hostile) fleeTimer = Mathf.Max(fleeTimer, 2.2f);
            else fleeTimer = 4f;
            Vector3 away = transform.position - from; away.y = 0;
            if (away.sqrMagnitude > 0.01f && cc != null && cc.enabled) cc.Move(away.normalized * 0.45f + Vector3.up * 0.05f);
            if (Health <= 0f) Die();
        }

        void Die()
        {
            dead = true;
            var gm = GameManager.I;
            int food = DropFood;
            if (gm != null && gm.Inventory != null)
            {
                gm.Inventory.Add(ItemId.Food, food);
                int cloth = Species == "Bear" || Species == "Deer" ? 1 : 0;
                if (cloth > 0) gm.Inventory.Add(ItemId.Cloth, cloth);
                gm.Notify($"Hunted {DisplayName}: +{food} Food{(cloth > 0 ? "  +1 Cloth" : "")}.");
            }
            if (cc != null) cc.enabled = false;
            if (visual != null) visual.localRotation = Quaternion.Euler(0, 0, 88f);
            Destroy(gameObject, 0.15f);
        }
    }
}
