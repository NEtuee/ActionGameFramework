using UnityEngine;

namespace GameFramework
{
    public enum ShotTargetType
    {
        Self,
        SpawnGimmick,
        Target,
        CatchTarget,
    }

    public enum ShotType
    {
        DirectionSpeed,
        AngleSpeed,
        SpeedHeight,
        TargetSpeed,
    }

    public struct ShotParams
    {
        public float speed;
        public Vector2 direction;
        public float gravity;

        public ShotParams(float speed, Vector2 direction, float gravity)
        {
            this.speed = speed;
            this.direction = direction;
            this.gravity = gravity;
        }

        public static ShotParams FromDirection(Vector2 direction, float speed)
        {
            float gravity = GlobalVariables.Instance.gv_ProjectileGravity;
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            return new ShotParams(speed, dir, gravity);
        }

        public static ShotParams FromAngle(float angleDeg, float speed, bool flipX)
        {
            float gravity = GlobalVariables.Instance.gv_ProjectileGravity;
            float rad = angleDeg * Mathf.Deg2Rad;
            float dirX = Mathf.Cos(rad);
            float dirY = Mathf.Sin(rad);
            if (flipX) dirX = -dirX;
            return new ShotParams(speed, new Vector2(dirX, dirY), gravity);
        }

        public static ShotParams FromTargetSpeed(Vector2 start, Vector2 target, float speed, bool useHighArc)
        {
            float gravity = GlobalVariables.Instance.gv_ProjectileGravity;
            float g = -gravity; // gravity is negative, g is positive magnitude

            float dx = target.x - start.x;
            float dy = target.y - start.y;
            float v2 = speed * speed;
            float v4 = v2 * v2;

            float discriminant = v4 - g * (g * dx * dx + 2f * dy * v2);

            if (discriminant < 0f)
            {
                // 도달 불가 → 최대 사거리 방향(45°)으로 fallback
                float sign = dx >= 0f ? 1f : -1f;
                float rad = 45f * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(sign * Mathf.Cos(rad), Mathf.Sin(rad));
                return new ShotParams(speed, dir, gravity);
            }

            float sqrtDisc = Mathf.Sqrt(discriminant);

            float tanLow, tanHigh;
            if (Mathf.Abs(dx) < 0.001f)
            {
                // 수직 발사
                Vector2 dir = dy >= 0f ? Vector2.up : Vector2.down;
                return new ShotParams(speed, dir, gravity);
            }

            float gx = g * dx;
            tanLow  = (v2 - sqrtDisc) / gx;
            tanHigh = (v2 + sqrtDisc) / gx;

            float tanTheta = useHighArc ? tanHigh : tanLow;
            float theta = Mathf.Atan(tanTheta);

            Vector2 direction = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
            if (dx < 0f && direction.x > 0f) direction = -direction;
            if (dx > 0f && direction.x < 0f) direction = -direction;

            return new ShotParams(speed, direction.normalized, gravity);
        }

        public static ShotParams FromSpeedHeight(Vector2 start, Vector2 target, float speed, float height)
        {
            float dx = target.x - start.x;
            float dy = target.y - start.y;

            float H = Mathf.Max(height, Mathf.Max(dy, 0f) + 0.1f);

            if (Mathf.Abs(dx) < 0.001f)
            {
                float gMag = (speed * speed) / (2f * H);
                return new ShotParams(speed, Vector2.up, -gMag);
            }

            float sqrtH = Mathf.Sqrt(H);
            float sqrtHdy = Mathf.Sqrt(H - dy);
            float K = sqrtH + sqrtHdy;

            float denom = (dx * dx) / (2f * K * K) + 2f * H;
            float gMag2 = (speed * speed) / denom;

            float vy = Mathf.Sqrt(2f * gMag2 * H);
            float vx = dx * Mathf.Sqrt(gMag2 * 0.5f) / K;

            Vector2 vel = new Vector2(vx, vy);
            Vector2 dir = vel.sqrMagnitude > 0.0001f ? vel.normalized : Vector2.up;

            return new ShotParams(speed, dir, -gMag2);
        }
    }

    public class ShotActorMovement : ActorMovementBase
    {
        public override ActorMovementType GetMovementType() => ActorMovementType.None;

        private ShotParams _params;
        private bool _hasParams = false;
        private bool _wantsEnd = false;

        public override bool WantsEndOverride() => _wantsEnd;
        public override bool TryGetRotation(out float rotationDeg)
        {
            if(_actor._actorType != ActorType.Gimmick)
            {
                rotationDeg = 0f;
                return false;
            }
            
            rotationDeg = _currentRotationDeg;
            return true;
        }

        public override bool TryGetAngularVelocity(out float angularVelocityDeg)
        {
            angularVelocityDeg = _currentAngularVelocityDeg;
            return true;
        }

        private Vector2 _currentVelocity;
        private float _elapsedTime;
        private float _currentRotationDeg;
        private float _currentAngularVelocityDeg;

        private const float kGimmickShotMinAngularSpeedDeg = 1000f;
        private const float kGimmickShotMaxAngularSpeedDeg = 2000f;
        private const float kShotParryOffset = 0.2f;

        // Bound (반사) 관련
        private const float kBoundSpeedRate = 0.5f;
        private const float kBoundMinSpeed = 1f;
        private const float kBoundSpeedCap = 30f;

        private int _maxBoundCount = 0;
        private int _currentBoundCount = 0;

        public void SetShotParams(in ShotParams shotParams)
        {
            _params = shotParams;
            _hasParams = true;

            Vector2 dir = shotParams.direction.sqrMagnitude > 0.0001f
                ? shotParams.direction.normalized
                : Vector2.right;

            _currentVelocity = dir * shotParams.speed;
            _elapsedTime = 0f;

            InitializeRotationOverride();
        }

        public void SetBoundParams(int maxBoundCount)
        {
            _maxBoundCount = maxBoundCount;
            _currentBoundCount = 0;
        }

        public bool TryGetRestartShotState(out ShotParams shotParams, out int maxBoundCount)
        {
            shotParams = default;
            maxBoundCount = 0;

            if (_hasParams == false)
                return false;

            Vector2 direction = _currentVelocity.sqrMagnitude > 0.0001f
                ? _currentVelocity.normalized
                : (_params.direction.sqrMagnitude > 0.0001f ? _params.direction.normalized : Vector2.right);

            float speed = _currentVelocity.magnitude;
            if (speed <= 0.0001f)
                speed = _params.speed;

            shotParams = new ShotParams(speed, direction, _params.gravity);
            maxBoundCount = _maxBoundCount;
            return true;
        }

        public override void Initialize()
        {
            _currentVelocity = Vector2.zero;
            _elapsedTime = 0f;
            _velocity = Vector2.zero;
            _wantsEnd = false;
            _currentRotationDeg = 0f;
            _currentAngularVelocityDeg = 0f;
            _maxBoundCount = 0;
            _currentBoundCount = 0;
        }

        public override void SetMovementInput(MovementInputBase movementInput)
        {
        }

        public override void OnUpdateMovement(float deltaTime)
        {
            if (!_hasParams)
            {
                _velocity = Vector2.zero;
                return;
            }

            _currentVelocity.y += _params.gravity * deltaTime;
            _elapsedTime += deltaTime;

            UpdateRotation(deltaTime);

            _velocity = _currentVelocity;
        }

        public override void OnMovementEnd()
        {
            _hasParams = false;
            _wantsEnd = false;
        }

        public override void ApplyPhysicsResult(float blockRate, float yAxisBlockRate, bool collided, Vector2 collisionNormal)
        {
            bool blocked = blockRate > 0f || yAxisBlockRate > 0f || collided;
            if (!blocked)
                return;

            if (_currentVelocity.y > 0f && collisionNormal.y > 0.5f)
                return;

            ActorBase collidedTargetActor = ResolveCollidedTargetActor();

            if (TryProcessShotParryReflect())
                return;

            // 바운드 횟수가 남아있고 최소 속도를 만족하면 반사
            if (_currentBoundCount < _maxBoundCount && _currentVelocity.magnitude >= kBoundMinSpeed)
            {
                PerformBound(collisionNormal, collidedTargetActor);
                return;
            }
            else
            {
                DispatchOnBoundEndEvent(collidedTargetActor);
            }

            _wantsEnd = true;
        }

        private bool TryProcessShotParryReflect()
        {
            if (_gimmickActorComponent == null || _actor == null)
                return false;

            SweepContactResult2D contact = _gimmickActorComponent._cachedContactResult;
            if (contact.hit == false || contact.hitActorId.IsValid() == false)
                return false;

            ActorBase parryActor = GameMaster.Instance._actorManager.GetActorById(contact.hitActorId);
            if (parryActor == null || parryActor._actorType != ActorType.Character)
                return false;

            AttackActorComponent defenderAttackComponent = parryActor.GetActorComponent<AttackActorComponent>();
            CharacterActorComponent defenderCharacterComponent = parryActor.GetActorComponent<CharacterActorComponent>();
            if (defenderAttackComponent == null || defenderCharacterComponent == null)
                return false;

            TargetActorComponent shotTargetComponent = _actor.GetActorComponent<TargetActorComponent>();
            if (shotTargetComponent != null && shotTargetComponent.IsEnemy(parryActor) == false)
                return false;

            if (TryGetRestartShotState(out ShotParams shotParams, out int maxBoundCount) == false)
                return false;

            DefenceType defenceType = defenderAttackComponent.GetCurrentDefenceType(AttackLevel.Light);
            if (defenceType != DefenceType.Parry)
                return false;

            Vector3 attackCenter = contact.point;
            defenderCharacterComponent.ApplyDefenceResult(_actor, null, ActorDefenceResultType.Parry);
            RestartShotFromParry(parryActor, shotParams, maxBoundCount, attackCenter);
            return true;
        }

        private void RestartShotFromParry(ActorBase parryActor, ShotParams shotParams, int maxBoundCount, Vector3 contactPoint)
        {
            Vector2 reflectedDirection = -shotParams.direction;
            if (reflectedDirection.sqrMagnitude <= 0.0001f)
                reflectedDirection = parryActor._direction.sqrMagnitude > 0.0001f ? parryActor._direction : Vector2.right;

            reflectedDirection.Normalize();

            ShotParams reflectedShotParams = new ShotParams(shotParams.speed, reflectedDirection, shotParams.gravity);
            TargetActorComponent parryTargetComponent = parryActor.GetActorComponent<TargetActorComponent>();

            _actor._summonActorId = parryActor._actorId;
            _actor.SetDirection(reflectedDirection);
            _actor.GetActorComponent<TargetActorComponent>()?.SetAllyInfo(parryTargetComponent != null ? parryTargetComponent._allyInfo : null);
            _actor._transform.position = contactPoint + (Vector3)(reflectedDirection * kShotParryOffset);

            if (_actor is GimmickActor gimmickActor)
                gimmickActor.ResetTriggers();

            _gimmickActorComponent.ClearCachedCollisionState();

            ActorMovementController movementController = GameEventHelper.GetMovementController(_actor);
            movementController?.StartShot(in reflectedShotParams, maxBoundCount);
        }

        private void PerformBound(Vector2 collisionNormal, ActorBase collidedTargetActor)
        {
            Vector2 normal = collisionNormal.sqrMagnitude > 0.0001f ? collisionNormal.normalized : Vector2.up;

            // 반사: v' = v - 2(v·n)n
            float dot = Vector2.Dot(_currentVelocity, normal);
            _currentVelocity = _currentVelocity - 2f * dot * normal;

            // 속도 감쇠
            _currentVelocity *= kBoundSpeedRate;

            // 최대 속도 제한
            if (kBoundSpeedCap > 0f)
            {
                float speed = _currentVelocity.magnitude;
                if (speed > kBoundSpeedCap)
                    _currentVelocity = _currentVelocity.normalized * kBoundSpeedCap;
            }

            _velocity = _currentVelocity;
            _currentBoundCount++;

            _currentAngularVelocityDeg *= kBoundSpeedRate;

            // OnBound 이벤트 발동
            DispatchOnBoundEvent(collidedTargetActor);

            if(_actor._actorType == ActorType.Gimmick)
                (_actor as GimmickActor).ResetTriggers();
        }

        private ActorBase ResolveCollidedTargetActor()
        {
            if (_gimmickActorComponent == null)
                return null;

            SweepContactResult2D contact = _gimmickActorComponent._cachedContactResult;
            if (contact.hit == false || contact.hitActorId.IsValid() == false)
                return null;

            return GameMaster.Instance._actorManager.GetActorById(contact.hitActorId);
        }

        private void DispatchOnBoundEvent(ActorBase targetActor)
        {
            if (_actor == null)
                return;

            if (_actor._actorType == ActorType.Character)
            {
                CharacterActorComponent characterComponent = _actor.GetActorComponent<CharacterActorComponent>();
                characterComponent?.ExecuteActionEventRegistry(EventRegistryID.kEventRegistryID_OnBound, targetActor);
            }
            else if (_actor._actorType == ActorType.Gimmick)
            {
                GimmickActorComponent gimmickComponent = _actor.GetActorComponent<GimmickActorComponent>();
                gimmickComponent?.ExecuteGimmickEvent(GimmickEventHash.OnBound, 0, targetActor);
            }
        }

        private void DispatchOnBoundEndEvent(ActorBase targetActor)
        {
            if (_actor == null)
                return;

            if (_actor._actorType == ActorType.Character)
            {
                CharacterActorComponent characterComponent = _actor.GetActorComponent<CharacterActorComponent>();
                characterComponent?.ExecuteActionEventRegistry(EventRegistryID.kEventRegistryID_OnBoundEnd, targetActor);
            }
            else if (_actor._actorType == ActorType.Gimmick)
            {
                GimmickActorComponent gimmickComponent = _actor.GetActorComponent<GimmickActorComponent>();
                gimmickComponent?.ExecuteGimmickEvent(GimmickEventHash.OnBoundEnd, 0, targetActor);
            }
        }

        public override void SustainVelocity(Vector2 velocity, ActorMovementType prevMovementType)
        {
        }

        private void InitializeRotationOverride()
        {
            _currentRotationDeg = _actor._transform.eulerAngles.z;
            _currentAngularVelocityDeg = GetRandomAngularVelocity();
        }

        private void UpdateRotation(float deltaTime)
        {
            _currentRotationDeg = Mathf.Repeat(_currentRotationDeg + _currentAngularVelocityDeg * deltaTime, 360f);
        }

        private static float GetRandomAngularVelocity()
        {
            float speed = Random.Range(kGimmickShotMinAngularSpeedDeg, kGimmickShotMaxAngularSpeedDeg);
            return Random.value < 0.5f ? -speed : speed;
        }
    }
}
