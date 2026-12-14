using PlantTouchZombie.AnimationSample;
using PlantTouchZombie.Data;
using UnityEngine;

namespace PlantTouchZombie.Gameplay
{
    // Separate from the animated layers so a jump or a tilted body cannot carry the shadow upwards.
    [DefaultExecutionOrder(100)]
    public sealed class ZombieGroundShadow : MonoBehaviour
    {
        ZombieController owner;
        SpriteRenderer oval;
        float width, deathAge;
        int groundOrder;
        RigZombieView imp;

        internal static void Attach(ZombieController zombie, int sortingOrder)
        {
            var child = new GameObject("Ground shadow");
            child.transform.SetParent(zombie.transform, false);
            var shadow = child.AddComponent<ZombieGroundShadow>();
            shadow.owner = zombie;
            if (zombie.Data.zombieType == ZombieType.Imp)
                shadow.imp = zombie.GetComponent<RigZombieView>();
            shadow.width = zombie.Data.zombieType switch
            {
                ZombieType.Imp => .79f,
                ZombieType.Gargantuar or ZombieType.BossFogGargantuar or ZombieType.BossShroomGargantuar => 1.85f,
                ZombieType.BossZomboss or ZombieType.BossShark => 2.25f,
                ZombieType.BombCart => 1.65f,
                ZombieType.Football or ZombieType.DuckyTube => 1.35f,
                _ => 1.13f
            };
            shadow.oval = child.AddComponent<SpriteRenderer>();
            shadow.oval.sprite = DropMotion.SoftOval();
            shadow.groundOrder = sortingOrder - 2;
            shadow.oval.sortingOrder = shadow.groundOrder;
            shadow.LateUpdate();
        }

        void LateUpdate()
        {
            if (!owner.IsAlive) deathAge += Time.deltaTime;
            if ((!owner.IsAlive || owner.IsPendingDeath) && owner.FallsInPool)
            {
                oval.enabled = false;
                return;
            }
            float fade = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.27f, 2f, deathAge));
            oval.enabled = !owner.IsSubmerged && fade > 0;
            if (!oval.enabled) return;

            var host = owner.transform;
            var pos = host.position;
            float ground = owner.GroundY + owner.PadHeight;
            oval.sortingOrder = groundOrder + (owner.OnLilyPad ? 1 : 0);
            float lift = Mathf.Clamp01((pos.y - owner.GroundY) / 1.4f);
            if (imp && imp.Playing == "thrown")
            {
                float u = imp.ThrowProgress;
                pos.x = Mathf.Lerp(imp.ThrowOrigin.x, pos.x, u);
                ground = Mathf.Lerp(imp.ThrowOrigin.y, ground, u);
                lift = Mathf.Clamp01(1f - u + .45f * Mathf.Sin(u * Mathf.PI));
            }
            if (owner.Data.zombieType == ZombieType.Basic)
            {
                pos.x += .105f;
                ground += .04f;
            }
            if (owner.RuntimeMovementTerrain == ZombieMovementTerrain.Flying)
                lift = Mathf.Max(lift, .65f);
            bool water = owner.IsInPool;
            float spread = width * (1f - .32f * lift);
            float alpha = (water ? .32f : .68f) * (1f - .65f * lift) * fade;
            alpha *= 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.35f,owner.EntryProgress));
            var scale = host.lossyScale;
            pos.y = ground + (water ? .055f : .015f);
            if (water && (owner.Data.zombieType == ZombieType.DuckyTube || owner.Data.zombieType == ZombieType.Snorkel))
                pos.y -= LaneLayout.WaterSwimmerDrop;
            transform.SetPositionAndRotation(pos, Quaternion.identity);
            transform.localScale = new Vector3(spread / Mathf.Max(.01f, Mathf.Abs(scale.x)),
                Mathf.Min(.47f, spread * .315f) / Mathf.Max(.01f, Mathf.Abs(scale.y)), 1);
            oval.color = new Color(1, 1, 1, alpha);
        }
    }
}
