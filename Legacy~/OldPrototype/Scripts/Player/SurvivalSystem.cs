using UnityEngine;

namespace Vanlife
{
    public class SurvivalSystem : MonoBehaviour
    {
        public float health = 100f, hunger = 85f, thirst = 80f, warmth = 100f, stamina = 100f;
        PlayerController player;

        public bool Exhausted { get { return stamina <= 1f; } }

        void Start() { player = GetComponent<PlayerController>(); }

        public void Consume(ItemDef d)
        {
            health = Mathf.Clamp(health + d.health, 0f, 100f);
            hunger = Mathf.Clamp(hunger + d.hunger, 0f, 100f);
            thirst = Mathf.Clamp(thirst + d.thirst, 0f, 100f);
            if (health <= 0f && Game.I != null && !Game.I.dead) Game.I.OnPlayerDied();
        }

        public void Set(float h, float hu, float th, float wa, float st)
        {
            health = h; hunger = hu; thirst = th; warmth = wa; stamina = st;
        }

        public void ResetStats()
        {
            health = 100f; hunger = 75f; thirst = 75f; warmth = 100f; stamina = 100f;
        }

        public void SleepRestore()
        {
            hunger = Mathf.Max(0f, hunger - 10f);
            thirst = Mathf.Max(0f, thirst - 12f);
            health = Mathf.Min(100f, health + 15f);
            stamina = 100f;
            warmth = 100f;
        }

        void Update()
        {
            if (Game.I == null || Game.I.dead || player == null) return;
            if (Game.I.clock == null) return;
            float dt = Time.deltaTime;

            hunger = Mathf.Max(0f, hunger - 0.016f * dt);
            thirst = Mathf.Max(0f, thirst - 0.022f * dt);

            if (player.sprinting) stamina = Mathf.Max(0f, stamina - 12f * dt);
            else stamina = Mathf.Min(100f, stamina + 9f * dt);

            bool warm = false;
            foreach (var cf in Game.I.campfires)
                if (cf != null && cf.IsWarm(transform.position)) { warm = true; break; }
            bool inVan = player.driving || (Game.I.van != null && (transform.position - Game.I.van.transform.position).sqrMagnitude < 9f);
            float temp = Game.I.clock.Temperature;
            if (warm) warmth = Mathf.Min(100f, warmth + 8f * dt);
            else if (inVan) warmth = Mathf.Min(100f, warmth + 2f * dt);
            else
            {
                float drain = 0.05f;
                if (temp < 10f) drain += (10f - temp) * 0.03f;
                if (Game.I.clock.weather == WeatherType.Rain || Game.I.clock.weather == WeatherType.Storm) drain += 0.2f;
                if (Game.I.clock.weather == WeatherType.Snow) drain += 0.25f;
                warmth = Mathf.Max(0f, warmth - drain * dt);
            }

            if (hunger <= 0f) health -= 0.4f * dt;
            if (thirst <= 0f) health -= 0.5f * dt;
            if (warmth <= 5f) health -= 0.35f * dt;
            if (health > 0f && hunger > 25f && thirst > 25f && warmth > 25f) health = Mathf.Min(100f, health + 0.25f * dt);
            if (health <= 0f)
            {
                health = 0f;
                Game.I.OnPlayerDied();
            }
        }
    }
}
