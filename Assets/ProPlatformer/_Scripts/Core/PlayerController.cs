using Myd.Common;
using Myd.Platform.Core;
using System;
using UnityEngine;

namespace Myd.Platform
{
    public struct Asix
    {
        public float moveX;
        public float MoveY;
    }

    /// <summary>
    /// 玩家操作控制器
    /// </summary>
    public partial class PlayerController
    {
        private readonly int GroundMask;
        private EnemyBlock[] solidEnemies;
        private ArenaBoss solidBoss;
        private float impactStunTimer;
        private float treeControlTimer;
        public bool SpinSkillActive { get; set; }
        public float SpinMoveMultiplier => this.SpinSkillActive && this.impactStunTimer <= 0f ? 1.15f : 1f;
        private const float ImpactStunDuration = 0.8f;
        private const float ImpactMoveMultiplier = 0.3f;
        private const float ImpactJumpMultiplier = 0.45f;
        public bool CanMoveForAttack => treeControlTimer <= 0f && this.impactStunTimer <= 0f && this.stateMachine.State != (int)EActionState.Dash;
        public bool CanAttack => treeControlTimer <= 0f && this.impactStunTimer <= 0f;
        public bool IsWallClimbing => stateMachine.State == (int)EActionState.Climb;
        private float? vineCenter;
        private Vector2 vineLimits;
        private const float VineClimbSpeed = 4f;
        private const float VineCenteringSpeed = 9f;

        public void SetVineReach(float? center, Vector2 limits)
        {
            vineCenter = center;
            vineLimits = limits;
        }
        public bool RidingVine { get; private set; }
        private bool vineRegrabBlocked;
        private int queuedVineDirection;
        private float vineInputBuffer;
        public bool MovingOnClimbSurface { get; private set; }
        public bool IsDashing => this.stateMachine.State == (int)EActionState.Dash;
        public bool DashCompletedNormally { get; set; }
        public int DashFacing { get; set; }

        public void ForestRise(float speed)
        {
            if (this.stateMachine.State == (int)EActionState.Dash || this.stateMachine.State == (int)EActionState.Climb)
                this.stateMachine.State = (int)EActionState.Normal;
            this.varJumpTimer = 0f;
            this.Speed.y = speed;
        }

        public void ForestSpringJump(Vector2 velocity)
        {
            ForestRise(velocity.y);
            this.Speed.x = velocity.x;
            this.Facing = velocity.x < 0f ? Facings.Left : Facings.Right;
        }

        public void ApplyTreeControl(float duration, Vector2 velocity)
        {
            stateMachine.State = (int)EActionState.Normal;
            varJumpTimer = ForceMoveXTimer = wallSpeedRetentionTimer = 0f;
            GameInput.Jump.ConsumeBuffer();
            GameInput.Dash.ConsumeBuffer();
            treeControlTimer = duration;
            Speed = velocity;
        }

        public void SetSolidEnemies(EnemyBlock[] enemies)
        {
            this.solidEnemies = enemies;
        }

        public void SetSolidBoss(ArenaBoss boss)
        {
            this.solidBoss = boss;
        }

        public void StaggerFromClash()
        {
            if (this.stateMachine.State == (int)EActionState.Dash)
            {
                this.stateMachine.State = (int)EActionState.Normal;
            }
            this.Speed = Vector2.zero;
            this.varJumpTimer = 0f;
            this.impactStunTimer = Mathf.Max(this.impactStunTimer, 0.2f);
        }

        private void OnEnemyCollision()
        {
            if (this.stateMachine.State != (int)EActionState.Dash)
            {
                return;
            }
            this.stateMachine.State = (int)EActionState.Normal;
            this.Speed = Vector2.zero;
            this.varJumpTimer = 0f;
            this.impactStunTimer = ImpactStunDuration;
        }

        float varJumpTimer;
        float varJumpSpeed; //
        int moveX;
        private float maxFall;
        private float fastMaxFall;

        private float dashCooldownTimer;                //冲刺冷却时间计数器，为0时，可以再次冲刺
        private float dashRefillCooldownTimer;          //
        public int dashes;
        public int lastDashes;
        private float wallSpeedRetentionTimer; // If you hit a wall, start this timer. If coast is clear within this timer, retain h-speed
        private float wallSpeedRetained;

        private bool onGround;
        private bool wasOnGround;
        
        public bool DashStartedOnGround { get; set; }

        public int ForceMoveX { get; set; }
        public float ForceMoveXTimer { get; set; }

        public int HopWaitX;   // If you climb hop onto a moving solid, snap to beside it until you get above it
        public float HopWaitXSpeed;

        public bool launched;
        public float launchedTimer;
        public float WallSlideTimer { get; set; } = Constants.WallSlideTime;
        public int WallSlideDir { get; set; }
        public JumpCheck JumpCheck { get; set; }    //土狼时间
        public WallBoost WallBoost { get; set; }    //WallBoost
        private FiniteStateMachine<BaseActionState> stateMachine;

        public ISpriteControl SpriteControl { get; private set; }
        //特效控制器
        public IEffectControl EffectControl { get; private set; } 
        //音效控制器
        public ISoundControl SoundControl { get; private set; }
        public ICamera camera { get; private set; }
        public PlayerController(ISpriteControl spriteControl, IEffectControl effectControl)
        {
            this.SpriteControl = spriteControl;
            this.EffectControl = effectControl;

            this.stateMachine = new FiniteStateMachine<BaseActionState>((int)EActionState.Size);
            this.stateMachine.AddState(new NormalState(this));
            this.stateMachine.AddState(new DashState(this));
            this.stateMachine.AddState(new ClimbState(this));
            this.GroundMask = LayerMask.GetMask("Ground");

            this.Facing  = Facings.Right;
            this.LastAim = Vector2.right;
        }

        public void RefreshAbility()
        {

            this.JumpCheck = new JumpCheck(this, Constants.EnableJumpGrace);

            if (!Constants.EnableWallBoost)
            {
                this.WallBoost = null;
            }
            else
            {
                this.WallBoost = this.WallBoost == null ? new WallBoost(this) : this.WallBoost;
            }
        }

        public void Init(Bounds bounds, Vector2 startPosition)
        {
            //根据进入的方式,决定初始状态
            this.stateMachine.State = (int)EActionState.Normal;
            this.lastDashes = this.dashes = 1;
            this.Position = startPosition;
            fallDistance = 0f;
            this.Position = FindNearestFreeSpawnPosition(this.Position);

            this.SpriteControl.SetSpriteScale(NORMAL_SPRITE_SCALE);

            this.bounds = bounds;
            this.cameraPosition = CameraTarget;
            //TODO 初始化尾巴颜色
            //Color color = NormalHairColor;
            //Gradient gradient = new Gradient();
            //gradient.SetKeys(
            //    new GradientColorKey[] { new GradientColorKey(color, 0.0f), new GradientColorKey(color, 1.0f) },
            //    new GradientAlphaKey[] { new GradientAlphaKey(1, 0.0f), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1.0f) }
            //);

            //this.player.SetTrailColor(gradient);

        }

        private Vector2 FindNearestFreeSpawnPosition(Vector2 requestedPosition)
        {
            if (this.GroundMask == 0 || !Physics2D.OverlapBox(
                    requestedPosition + this.collider.position,
                    this.collider.size,
                    0f,
                    this.GroundMask))
            {
                return requestedPosition;
            }

            // If a scene spawn point is embedded in geometry, move to the nearest
            // clear spot instead of starting the controller inside a wall/floor.
            const float searchStep = 0.1f;
            const int maxSteps = 40;
            Vector2[] directions =
            {
                Vector2.up, Vector2.left, Vector2.right,
                (Vector2.up + Vector2.left).normalized,
                (Vector2.up + Vector2.right).normalized,
                Vector2.down, Vector2.left + Vector2.down, Vector2.right + Vector2.down
            };

            for (int step = 1; step <= maxSteps; step++)
            {
                float distance = step * searchStep;
                for (int i = 0; i < directions.Length; i++)
                {
                    Vector2 candidate = requestedPosition + directions[i] * distance;
                    if (!Physics2D.OverlapBox(candidate + this.collider.position, this.collider.size, 0f, this.GroundMask))
                    {
                        return candidate;
                    }
                }
            }

            Debug.LogWarning("Player spawn overlaps Ground and no nearby free position was found.");
            return requestedPosition;
        }

        public void Update(float deltaTime)
        {
            int horizontal = Math.Sign(UnityEngine.Input.GetAxisRaw("Horizontal"));
            int vertical = ReadVineInput(deltaTime, horizontal);
            bool dropPressed = UnityEngine.Input.GetKeyDown(KeyCode.S) || UnityEngine.Input.GetKeyDown(KeyCode.DownArrow);
            UpdateWithMovementInput(deltaTime, horizontal, vertical, dropPressed);
        }

        private int ReadVineInput(float deltaTime, int horizontal)
        {
            bool up = UnityEngine.Input.GetKey(KeyCode.W) || UnityEngine.Input.GetKey(KeyCode.UpArrow);
            bool down = UnityEngine.Input.GetKey(KeyCode.S) || UnityEngine.Input.GetKey(KeyCode.DownArrow);
            int held = up || down ? (up ? 1 : 0) - (down ? 1 : 0) : MoveY;
            if (!vineCenter.HasValue || horizontal != 0 || (up && down))
            {
                vineInputBuffer = 0f;
                return held;
            }

            bool upPressed = UnityEngine.Input.GetKeyDown(KeyCode.W) || UnityEngine.Input.GetKeyDown(KeyCode.UpArrow);
            bool downPressed = UnityEngine.Input.GetKeyDown(KeyCode.S) || UnityEngine.Input.GetKeyDown(KeyCode.DownArrow);
            if (upPressed != downPressed && !vineRegrabBlocked)
            {
                queuedVineDirection = upPressed ? 1 : -1;
                vineInputBuffer = .085f;
            }
            if (held != 0) return held;

            int queued = vineInputBuffer > 0f ? queuedVineDirection : 0;
            vineInputBuffer = Mathf.Max(0f, vineInputBuffer - deltaTime);
            return queued;
        }

        private void UpdateWithMovementInput(float deltaTime, int horizontal, int vertical, bool dropPressed)
        {
            MovingOnClimbSurface = false;
            UpdateDroppedPlatform();
            if (treeControlTimer > 0f)
            {
                RidingVine = false;
                treeControlTimer -= deltaTime;
                wasOnGround = onGround;
                onGround = Speed.y <= 0f && CheckGround();
                Speed.x = Mathf.MoveTowards(Speed.x, 0f, 17f * deltaTime);
                Speed.y = Mathf.MoveTowards(Speed.y, Constants.MaxFall, Constants.Gravity * deltaTime);
                UpdateCollideX(Speed.x * deltaTime);
                UpdateCollideY(Speed.y * deltaTime);
                GameInput.Jump.ConsumeBuffer();
                GameInput.Dash.ConsumeBuffer();
                UpdateCamera(deltaTime);
                return;
            }
            //更新各个组件中变量的状态
            {
                //Get ground
                wasOnGround = onGround;
                if (Speed.y <= 0)
                {
                    this.onGround = CheckGround();//碰撞检测地面
                }
                else
                {
                    this.onGround = false;
                }

                if (dropPressed && onGround) DropThroughOneWayFloor();

                //Wall Slide
                if (this.WallSlideDir != 0)
                {
                    this.WallSlideTimer = Math.Max(this.WallSlideTimer - deltaTime, 0);
                    this.WallSlideDir = 0;
                }
                if (this.onGround && this.stateMachine.State != (int)EActionState.Climb)
                {
                    this.WallSlideTimer = Constants.WallSlideTime;
                }
                //Wall Boost, 不消耗体力WallJump
                this.WallBoost?.Update(deltaTime);
                
                //跳跃检查
                this.JumpCheck?.Update(deltaTime);

                //Dash
                {
                    if (dashCooldownTimer > 0)
                        dashCooldownTimer -= deltaTime;
                    if (dashRefillCooldownTimer > 0)
                    {
                        dashRefillCooldownTimer -= deltaTime;
                    }
                    else if (onGround)
                    {
                        RefillDash();
                    }
                }

                //Var Jump
                if (varJumpTimer > 0)
                {
                    varJumpTimer -= deltaTime;
                }

                //Force Move X
                if (ForceMoveXTimer > 0)
                {
                    ForceMoveXTimer -= deltaTime;
                    this.moveX = ForceMoveX;
                }
                else
                {
                    //输入
                    this.moveX = horizontal;
                }

                //Facing
                if (moveX != 0 && this.stateMachine.State != (int)EActionState.Climb)
                {
                    Facing = (Facings)moveX;
                }
                //Aiming
                LastAim = GameInput.GetAimVector(Facing);

                //撞墙以后的速度保持，Wall Speed Retention，用于撞开
                if (wallSpeedRetentionTimer > 0)
                {
                    if (Math.Sign(Speed.x) == -Math.Sign(wallSpeedRetained))
                        wallSpeedRetentionTimer = 0;
                    else if (!CollideCheck(Position, Vector2.right * Math.Sign(wallSpeedRetained)))
                    {
                        Speed.x = wallSpeedRetained;
                        wallSpeedRetentionTimer = 0;
                    }
                    else
                        wallSpeedRetentionTimer -= deltaTime;
                }

                //Hop Wait X
                if (this.HopWaitX != 0)
                {
                    if (Math.Sign(Speed.x) == -HopWaitX || Speed.y < 0)
                        this.HopWaitX = 0;
                    else if (!CollideCheck(Position, Vector2.right * this.HopWaitX))
                    {
                        Speed.x = this.HopWaitXSpeed;
                        this.HopWaitX = 0;
                    }
                }

                //Launch Particles
                if (launched)
                {
                    var sq = Speed.SqrMagnitude();
                    if (sq < Constants.LaunchedMinSpeedSq)
                        launched = false;
                    else
                    {
                        var was = launchedTimer;
                        launchedTimer += deltaTime;

                        if (launchedTimer >= .5f)
                        {
                            launched = false;
                            launchedTimer = 0;
                        }
                        else if (Calc.OnInterval(launchedTimer, was, 0.15f))
                        {
                            EffectControl.SpeedRing(this.Position, this.Speed.normalized);
                        }
                    }
                }
                else
                    launchedTimer = 0;

            }

            bool stunned = impactStunTimer > 0f;
            bool jumpFromVine = RidingVine && vineCenter.HasValue && !onGround && GameInput.Jump.Pressed();
            UpdateVineGrip(vertical, horizontal != 0, stunned);
            if (RidingVine && !CanDash)
            {
                MoveAlongVine(vertical, deltaTime);
            }
            else
            {
                float previousVerticalSpeed = Speed.y;
                if (RidingVine)
                {
                    vineRegrabBlocked = true;
                    RidingVine = false;
                    stateMachine.State = (int)Dash();
                }
                else
                {
                    stateMachine.Update(deltaTime);
                }
                if (jumpFromVine && !stunned && !IsDashing && !IsWallClimbing && Speed.y <= 0f) Jump();

                if (stunned)
                {
                    impactStunTimer = Mathf.Max(0f, impactStunTimer - deltaTime);
                    Speed.x = Mathf.Clamp(Speed.x, -Constants.MaxRun * ImpactMoveMultiplier,
                        Constants.MaxRun * ImpactMoveMultiplier);
                    if (Speed.y > 0f && Speed.y > previousVerticalSpeed + .01f)
                    {
                        Speed.y *= ImpactJumpMultiplier;
                        varJumpSpeed = Speed.y;
                    }
                }

                UpdateCollideX(Speed.x * deltaTime);
                float beforeY = Position.y;
                UpdateCollideY(Speed.y * deltaTime);
                if (IsWallClimbing) MovingOnClimbSurface = (Position.y - beforeY) * MoveY > .001f;
            }

            UpdateHair(deltaTime);
            UpdateCamera(deltaTime);
        }

        private void UpdateVineGrip(int vertical, bool movingSideways, bool stunned)
        {
            if (movingSideways && RidingVine) Speed.y = 0f;
            if (!vineCenter.HasValue || vertical == 0) vineRegrabBlocked = false;
            if (!vineCenter.HasValue || movingSideways || stunned || IsDashing || vineRegrabBlocked || (vertical < 0 && onGround))
            {
                RidingVine = false;
                return;
            }

            if (GameInput.Jump.Pressed())
            {
                vineRegrabBlocked = vertical != 0;
                RidingVine = false;
                return;
            }

            if (vertical != 0)
            {
                if (IsWallClimbing) stateMachine.State = (int)EActionState.Normal;
                RidingVine = true;
                varJumpTimer = 0f;
            }
        }

        private void MoveAlongVine(int vertical, float deltaTime)
        {
            float centerStep = Mathf.MoveTowards(Position.x, vineCenter.Value, VineCenteringSpeed * deltaTime) - Position.x;
            Speed = Vector2.zero;
            UpdateCollideX(centerStep);
            float before = Position.y;
            float target = Mathf.Clamp(before + vertical * VineClimbSpeed * deltaTime, vineLimits.x, vineLimits.y);
            UpdateCollideY(target - before);
            MovingOnClimbSurface = (Position.y - before) * vertical > .001f;
        }

        public void Jump()
        {
            GameInput.Jump.ConsumeBuffer();
            this.JumpCheck?.ResetTime();
            this.WallSlideTimer = Constants.WallSlideTime;
            this.WallBoost?.ResetTime();
            this.varJumpTimer = Constants.VarJumpTime;
            this.Speed.x += Constants.JumpHBoost * moveX;
            this.Speed.y = Constants.JumpSpeed;
            //Speed += LiftBoost;
            this.varJumpSpeed = this.Speed.y;
            
            this.PlayJumpEffect(SpritePosition, Vector2.up);
        }

        //SuperJump，表示在地面上或者土狼时间内，Dash接跳跃。
        //数值方便和Jump类似，数值变大。
        //Dash->Jump->Dush
        public void SuperJump()
        {
            GameInput.Jump.ConsumeBuffer();
            this.JumpCheck?.ResetTime();
            varJumpTimer = Constants.VarJumpTime;
            this.WallSlideTimer = Constants.WallSlideTime;
            this.WallBoost?.ResetTime();

            this.Speed.x = Constants.SuperJumpH * (int)Facing;
            this.Speed.y = Constants.JumpSpeed;
            //Speed += LiftBoost;

            varJumpSpeed = Speed.y;
            //TODO 
            launched = true;

            this.PlayJumpEffect(this.SpritePosition, Vector2.up);
        }

        //在墙边情况下的，跳跃。主要需要考虑当前跳跃朝向
        public void WallJump(int dir)
        {
            GameInput.Jump.ConsumeBuffer();
            this.JumpCheck?.ResetTime();
            varJumpTimer = Constants.VarJumpTime;
            this.WallSlideTimer = Constants.WallSlideTime;
            this.WallBoost?.ResetTime();
            if (moveX != 0)
            {
                this.ForceMoveX = dir;
                this.ForceMoveXTimer = Constants.WallJumpForceTime;
            }

            Speed.x = Constants.WallJumpHSpeed * dir;
            Speed.y = Constants.JumpSpeed;
            //TODO 考虑电梯对速度的加成
            //Speed += LiftBoost;
            varJumpSpeed = Speed.y;

            //墙壁粒子效果。
            if (dir == -1)
                this.PlayJumpEffect(this.RightPosition, Vector2.left);
            else
                this.PlayJumpEffect(this.LeftPosition, Vector2.right);
            
        }

        public void ClimbJump()
        {
            if (!onGround)
            {
                //Stamina -= ClimbJumpCost;

                //sweatSprite.Play("jump", true);
                //Input.Rumble(RumbleStrength.Light, RumbleLength.Medium);
            }
            Jump();
            WallBoost?.Active();
        }

        //在墙边Dash时，当前按住上，不按左右时，执行SuperWallJump
        public void SuperWallJump(int dir)
        {
            GameInput.Jump.ConsumeBuffer();
            this.JumpCheck?.ResetTime();
            varJumpTimer = Constants.SuperWallJumpVarTime;
            this.WallSlideTimer = Constants.WallSlideTime;
            this.WallBoost?.ResetTime();

            Speed.x = Constants.SuperWallJumpH * dir;
            Speed.y = Constants.SuperWallJumpSpeed;
            //Speed += LiftBoost;
            varJumpSpeed = Speed.y;
            launched = true;

            if (dir == -1)
                this.PlayJumpEffect(this.RightPosition, Vector2.left);
            else
                this.PlayJumpEffect(this.LeftPosition, Vector2.right);
        }

        public bool RefillDash()
        {
            if (this.dashes < Constants.MaxDashes)
            {
                this.dashes = Constants.MaxDashes;
                return true;
            }
            else
                return false;
        }

        
        

        public bool CanDash
        {
            get
            {
                return impactStunTimer <= 0f && GameInput.Dash.Pressed() && dashCooldownTimer <= 0 && this.dashes > 0;
            }
        }

        public float WallSpeedRetentionTimer
        {
            get { return this.wallSpeedRetentionTimer; }
            set { this.wallSpeedRetentionTimer = value; }
        }
        public Vector2 Speed;

        public object Holding => null;

        public bool OnGround => this.onGround;
        private Color groundColor = Color.white;
        public Color GroundColor => this.groundColor;
        public Vector2 Position { get; private set; }
        //表示进入爬墙状态有0.1秒时间,不发生移动，为了让玩家看清发生了爬墙的动作
        public float ClimbNoMoveTimer { get; set; }
        public float VarJumpSpeed => this.varJumpSpeed;

        public float VarJumpTimer
        {
            get
            {
                return this.varJumpTimer;
            }
            set
            {
                this.varJumpTimer = value;
            }
        }

        public int MoveX => moveX;
        public int MoveY => Math.Sign(UnityEngine.Input.GetAxisRaw("Vertical"));

        public float MaxFall { get => maxFall; set => maxFall = value; }
        public float DashCooldownTimer { get => dashCooldownTimer; set => dashCooldownTimer = value; }
        public float DashRefillCooldownTimer { get => dashRefillCooldownTimer; set => dashRefillCooldownTimer = value; }
        public Vector2 LastAim { get; set; }
        public Facings Facing { get; set; }  //当前朝向
        public EActionState Dash()
        {
            //wasDashB = Dashes == 2;
            this.dashes = Math.Max(0, this.dashes - 1);
            GameInput.Dash.ConsumeBuffer();
            return EActionState.Dash;
        }
        public void SetState(int state)
        {
            this.stateMachine.State = state;
        }

        public bool IsFall
        {
            get
            {
                return !this.wasOnGround && this.OnGround;
            }
        }
    }

}
