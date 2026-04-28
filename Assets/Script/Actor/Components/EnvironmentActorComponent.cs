using GameFramework;
using UnityEngine;

public class EnvironmentActorComponent : ActorComponentBase
{
    public override ActorComponentType GetActorComponentType() => ActorComponentType.Environment;

    public bool _ropeAnchorValid = false;
    public Vector3 _ropeAnchorPosition{get; private set;} = Vector3.zero;

    public float _wallDistance { get; private set; } = float.MaxValue;
    public Vector3 _wallPosition { get; private set; } = Vector3.zero;
    public bool _wallValid { get; private set; } = false;
    public Vector3 _wallNormal { get; private set; } = Vector3.zero;
    public Collider2D _wallCollider { get; private set; } = null;
    public ActorID _wallActorId { get; private set; } = ActorID.Invalid;
    public bool _wallUpValid { get; private set; } = false;
    public Vector3 _wallUpStartPosition { get; private set; } = Vector3.zero;
    public Vector3 _wallUpEndPosition { get; private set; } = Vector3.zero;

    private const float kSkinWidth = 0.1f;
    private const float kWallUpMaxHeight = 1.5f;
    private const float kWallUpStartHeight = 1.5f;
    private const float kWallUpGroundCheckDistance = 0.2f;
    private const float kWallUpSearchExtraDistance = 0.1f;
    private const float kWallFootMaxXDelta = 0.15f;

    private readonly Collider2D[] _overlapResults = new Collider2D[4];

#if UNITY_EDITOR
    public bool _showDebugInfo = false;
#endif

    public override void OnUpdateFrame(float deltaTime)
    {
        base.OnUpdateFrame(deltaTime);

        if(_ownerActor._effectiveControlType == ActorControlType.Input)
        {
            CharacterActorComponent characterComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
            if (characterComponent != null && characterComponent._currentMovementType != ActorMovementType.WallUp)
                UpdateWallAndWallUpInfo();
        }

#if UNITY_EDITOR
        if (_showDebugInfo)
        {
            DebugTextManager.Instance.ShowObjectText("WallUpValid", _ownerActor.gameObject, $"WallUpValid: {_wallUpValid}", 0f, Color.black);
            if (_wallUpValid)
            {
                DebugTextManager.Instance.ShowObjectText("WallUpStart", _ownerActor.gameObject, $"WallUpStart: {_wallUpStartPosition}", 0f, Color.black);
                DebugTextManager.Instance.ShowObjectText("WallUpEnd", _ownerActor.gameObject, $"WallUpEnd: {_wallUpEndPosition}", 0f, Color.black);
                GizmoHelper.Instance.DrawCircle(_wallUpStartPosition, 0.15f, Color.cyan);
                GizmoHelper.Instance.DrawCircle(_wallUpEndPosition, 0.15f, Color.magenta);
                GizmoHelper.Instance.DrawArrow(_wallUpStartPosition, _wallUpEndPosition, Color.yellow, 0.05f);
            }
        }
#endif

        if(_ownerActor._effectiveControlType != ActorControlType.Input)
            return;

        if(_ownerActor.GetActorComponent<CharacterActorComponent>()._currentMovementType != ActorMovementType.RopeSwing)
        {
            float searchDistance = GlobalVariables.Instance.gv_RopeAnchorSearchDistance;
            GizmoHelper.Instance.DrawCircle(_ownerActor._transform.position, searchDistance, Color.green);
            Transform anchor = GameMaster.Instance._worldMapManager.GetNearestRopeAnchor(_ownerActor._transform.position, _ownerActor._direction, searchDistance);

            if(anchor != null)
            {
                _ropeAnchorValid = true;
                _ropeAnchorPosition = anchor.position;
            }
            else
            {
                _ropeAnchorValid = false;
            }
        }
    }

    private void UpdateWallAndWallUpInfo()
    {
        _wallDistance = float.MaxValue;
        _wallPosition = Vector3.zero;
        _wallValid = false;
        _wallNormal = Vector3.zero;
        _wallCollider = null;
        _wallActorId = ActorID.Invalid;
        _wallUpValid = false;
        _wallUpStartPosition = Vector3.zero;
        _wallUpEndPosition = Vector3.zero;

        CharacterActorComponent characterComponent = _ownerActor.GetActorComponent<CharacterActorComponent>();
        if (characterComponent == null || characterComponent._characterInfo == null)
            return;

        CharacterPhysicsController physicsController = characterComponent._characterPhysicsController;
        if (physicsController == null)
            return;

        float capsuleRadius = characterComponent._characterInfo._capsuleSize.x;
        float capsuleHeight = characterComponent._characterInfo._capsuleSize.y;

        Vector2 direction = _ownerActor._direction;
        if (direction == Vector2.zero)
            direction = characterComponent._flipState ? Vector2.left : Vector2.right;
        if (direction == Vector2.zero)
            return;

        Vector2 capsuleCenter = _ownerActor._transform.position + (Vector3.up * capsuleHeight * 0.5f);
        int wallLayerMask = physicsController._groundLayer;

        RaycastHit2D wallHit = Physics2D.CircleCast(capsuleCenter, capsuleRadius, direction, capsuleRadius * 0.5f, wallLayerMask);
        if (wallHit.collider == null)
            return;

        Vector2 footOrigin = _ownerActor._transform.position + (Vector3.up * capsuleRadius);

        RaycastHit2D footHit = Physics2D.Raycast(footOrigin, direction, capsuleRadius * 2f, wallLayerMask);
        if (footHit.collider == null)
            return;

        if (Mathf.Abs(footHit.point.x - wallHit.point.x) > kWallFootMaxXDelta)
            return;

        _wallDistance = Mathf.Max(wallHit.distance - capsuleRadius, 0f);
        _wallPosition = wallHit.point;
        _wallValid = true;
        _wallNormal = wallHit.normal;
        _wallCollider = wallHit.collider;

        if (wallHit.collider.TryGetComponent<GimmickActor>(out var gimmickActor))
            _wallActorId = gimmickActor._actorId;
        else
            _wallActorId = ActorID.Invalid;

        Vector2 topCheckCenter = wallHit.point + direction * (capsuleRadius - kSkinWidth);
        float searchHeight = kWallUpMaxHeight + kWallUpSearchExtraDistance;
        Vector2 topCastOrigin = topCheckCenter + Vector2.up * kWallUpMaxHeight;

        int groundLayerMask = physicsController._groundLayer | physicsController._oneWayPlatformLayer;
        if (Physics2D.OverlapCircle(topCastOrigin, capsuleRadius, groundLayerMask) != null)
            return;

        RaycastHit2D groundHit = Physics2D.CircleCast(topCastOrigin, capsuleRadius, Vector2.down, searchHeight, groundLayerMask);
        if (groundHit.collider == null)
            return;

        Vector3 standPosition = new Vector3(topCheckCenter.x, groundHit.point.y, _ownerActor._transform.position.z);
        if (!physicsController.CheckGround(standPosition, kWallUpGroundCheckDistance, out Collider2D _, out float _, out Vector3 _))
            return;

        if (!HasStandSpace(standPosition, capsuleHeight, capsuleRadius, groundHit.collider, groundLayerMask))
            return;

        Vector3 endPosition = standPosition;
        Vector3 startPosition = endPosition - (Vector3)(direction * (capsuleRadius * 2f - kSkinWidth)) + (Vector3.down * kWallUpStartHeight);

        Vector3 offset = Vector3.up * (capsuleRadius + kSkinWidth);

        if (IsPathBlocked(startPosition + offset, endPosition + offset, capsuleRadius, groundLayerMask, groundHit.collider))
            return;

        _wallUpValid = true;
        _wallUpStartPosition = startPosition;
        _wallUpEndPosition = endPosition;
    }

    private bool HasStandSpace(Vector3 standPosition, float capsuleHeight, float capsuleRadius, Collider2D groundCollider, int layerMask)
    {
        Vector2 capsuleCenter = standPosition + (Vector3.up * capsuleHeight * 0.5f);
        Vector2 capsuleSize = new Vector2(capsuleRadius * 2f, capsuleHeight);

        ContactFilter2D contactFilter = new ContactFilter2D();
        contactFilter.useTriggers = false;
        contactFilter.SetLayerMask(layerMask);

        int hitCount = Physics2D.OverlapCapsule(capsuleCenter, capsuleSize, CapsuleDirection2D.Vertical, 0f, contactFilter, _overlapResults);
        if (hitCount == 0)
            return true;

        if (hitCount == 1 && _overlapResults[0] == groundCollider)
            return true;

        return false;
    }

    private bool IsPathBlocked(Vector3 startPosition, Vector3 endPosition, float capsuleRadius, int layerMask, Collider2D groundCollider)
    {
        Vector2 direction = endPosition - startPosition;
        direction.y = 0f;

        float distance = direction.magnitude;
        direction.Normalize();

        if(distance < Mathf.Epsilon)
            return false;

        RaycastHit2D hit = Physics2D.CircleCast(endPosition, capsuleRadius, direction, distance, layerMask);
        if (hit.collider == null)
            return false;

        if (hit.collider == groundCollider)
            return false;

        return true;
    }
}
