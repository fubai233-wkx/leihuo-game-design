using System.Collections.Generic;
using UnityEngine;

namespace Myd.Platform
{
    public partial class Game
    {
        private enum Trait { Empty, Shot, Rush, Shield }
        private static readonly string[] TraitNames={"空","射击","强冲","举盾"};
        private static readonly float[] Cooldown={0,.8f,3f,4f};
        private readonly Trait[] slots=new Trait[2];
        private readonly float[] remaining=new float[4];
        private readonly HashSet<EnemyBlock> rushed=new HashSet<EnemyBlock>();
        private sealed class Seed { public GameObject art; public Vector2 direction; public float life; }
        private readonly List<Seed> seeds=new List<Seed>();
        private int chosen, rushFacing, shieldFacing;
        private float rushDistance, shieldTime;
        private GameObject shieldVisual;

        private Trait SourceTrait(EnemyBlock enemy)
        {
            switch(enemy.ForestKind)
            {
                case 1:return Trait.Rush;
                case 4:return Trait.Shot;
                case 5:return Trait.Shield;
                default:return Trait.Empty;
            }
        }

        public void RecordPurification(EnemyBlock enemy)
        {
            Trait trait = SourceTrait(enemy);
            if (!forestMode || guardianArena || trait == Trait.Empty) return;
            StartCoroutine(PurificationFlight(enemy.transform.position, trait));
            if (Knows(trait)) return;
            knownTraits |= 1 << (int)trait;
            RefreshButtons();
            int free = System.Array.IndexOf(slots, Trait.Empty);
            if (free >= 0) chosen = free;
            slots[chosen] = trait;
            recordedCreature = enemy.GetComponent<SpriteRenderer>().sprite;
            recordedTrait = trait;
            discoveryTime = 2.8f;
            ForestNotice("净化成功  ·  " + enemy.name + "的「" + TraitNames[(int)trait] + "」已装备");
            forestNoticeTimer = 3.2f;
        }

        private static Color TraitColor(Trait trait)
        {
            if(trait==Trait.Shot) return new Color(1,.62f,.23f);
            if(trait==Trait.Rush) return new Color(.7f,.95f,.35f);
            return new Color(.55f,.88f,1);
        }

        private void TickTraits(float dt)
        {
            discoveryTime = Mathf.Max(0f, discoveryTime - dt);
            for(int i=1;i<remaining.Length;i++) remaining[i]=Mathf.Max(0,remaining[i]-dt);
            if(Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E))
            {
                chosen=Input.GetKeyDown(KeyCode.Q)?0:1;
            }
            if (!guardianArena && Input.GetKeyDown(KeyCode.F) && CanConsultArchive(player.Position))
                ExchangeReserve();
            shieldTime=Mathf.Max(0,shieldTime-dt);
            if (Input.GetMouseButtonDown(1)) UseEquippedTrait(player.Facing);
            if(rushDistance>0) AdvanceRush(dt);
            for(int i=seeds.Count-1;i>=0;i--)
                if(AdvanceSeed(seeds[i],dt)) { Destroy(seeds[i].art); seeds.RemoveAt(i); }
            shieldVisual.SetActive(shieldTime>0);
            shieldVisual.transform.position=player.Position+new Vector2(.57f*shieldFacing,-.18f);
        }

        private void UseEquippedTrait(int facing)
        {
            Trait trait = slots[chosen];
            if (!player.CanAttack || trait == Trait.Empty || remaining[(int)trait] > 0f || rushDistance > 0f) return;
            remaining[(int)trait] = Cooldown[(int)trait];
            switch (trait)
            {
                case Trait.Shot:
                    FireForestSeed(player.Position + Vector2.down * .18f, Vector2.right * facing);
                    break;
                case Trait.Shield:
                    shieldTime = 1.25f;
                    shieldFacing = facing;
                    shieldVisual.GetComponentInChildren<SpriteRenderer>().flipX = facing > 0;
                    break;
                case Trait.Rush:
                    rushDistance = 4.4f;
                    rushFacing = facing;
                    rushed.Clear();
                    StartCoroutine(RuneBurst(player.Position + Vector2.down * .24f, Trait.Rush));
                    break;
            }
        }

        private void FireForestSeed(Vector2 origin, Vector2 direction)
        {
            var seed = ForestBlock("Seed", origin, new Vector2(.64f,.43f), Color.white, false, 12, TraitMark(Trait.Shot));
            seed.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 32f);
            seed.GetComponentInChildren<SpriteRenderer>().sortingLayerName = "Player";
            seeds.Add(new Seed { art = seed, direction = direction, life = .85f });
        }

        private bool BlocksForestHit(EnemyBlock enemy)
        {
            if (shieldTime <= 0f || enemy.IncomingSide(player.Position.x) * shieldFacing <= 0f) return false;
            if (enemy.IsRanged)
            {
                Vector2 origin = player.Position + new Vector2(.50f * shieldFacing, -.18f);
                Vector2 back = (Vector2)enemy.transform.position - origin;
                if (back.sqrMagnitude > .001f) FireForestSeed(origin, back.normalized);
                ForestNotice("镜返  ·  飞籽反弹");
            }
            ShowBladeImpact(player.Position + Vector2.right * .5f * shieldFacing, shieldFacing, false);
            return true;
        }

        private void AdvanceRush(float dt)
        {
            Vector2 start=player.Position;
            float step=Mathf.Min(rushDistance,22f*dt);
            player.MoveForUltimate(rushFacing*step);
            float moved=Mathf.Abs(player.Position.x-start.x);
            rushDistance=moved+.015f<step ? 0 : Mathf.Max(0,rushDistance-step);
            Bounds swept=new Bounds((start+player.Position)*.5f+Vector2.down*.25f,new Vector3(moved+.8f,1.02f,1));
            foreach(EnemyBlock enemy in enemies)
                if(enemy!=null && enemy.IsAlive && swept.Intersects(enemy.Bounds) && rushed.Add(enemy))
                {
                    if (enemy.BreakForestGuard()) ForestNotice("破盾  ·  镜翅蜂失去防御");
                    enemy.TakeDamage(20,start);
                }
        }

        private bool AdvanceSeed(Seed seed,float dt)
        {
            float step=16f*Mathf.Min(dt,seed.life);
            Vector2 origin=seed.art.transform.position;
            Vector2 direction=seed.direction;
            RaycastHit2D wall=Physics2D.CircleCast(origin,.09f,direction,step,LayerMask.GetMask("Ground"));
            float closest=wall ? wall.distance : step;
            EnemyBlock victim=null;
            foreach(EnemyBlock enemy in enemies)
            {
                if(enemy==null || !enemy.IsAlive) continue;
                Bounds bounds=enemy.Bounds;
                bounds.Expand(.18f);
                float distance=0;
                if(!bounds.Contains(origin) && !bounds.IntersectRay(new Ray(origin,direction),out distance)) continue;
                if(distance>=0 && distance<=closest) { closest=distance; victim=enemy; }
            }
            if (TryPressButtonWithSeed(origin, direction, closest)) return true;
            if (victim != null)
            {
                bool counter = victim.InterruptForestCharge();
                victim.TakeDamage(counter ? 20 : 12, origin);
                if (counter) ForestNotice("截击  ·  打断了角壳蜗蓄力");
                ShowBladeImpact(origin + direction * closest, direction.x < 0 ? -1 : 1, counter);
                return true;
            }
            seed.art.transform.position=origin+direction*closest;
            seed.life-=dt;
            return wall || seed.life<=0;
        }

    }
}
