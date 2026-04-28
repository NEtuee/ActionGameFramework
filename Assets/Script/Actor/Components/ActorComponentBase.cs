using UnityEngine;

namespace GameFramework
{

    // enum 순서가 실행 순서
    public enum ActorComponentType
    {
        Status,
        Cooltime,
        Environment,
        Interaction,
        Attack,
        AI,
        Character,
        Gimmick,
        Target,
        Inventory,
        Skill,
        Input,
        Effect,
        Render,
        Catch,
    }

    public abstract class ActorComponentBase
    {

        public abstract ActorComponentType GetActorComponentType();

        // 액터에 컴포넌트가 추가된 직후
        public virtual void OnComponentAdded() { }
        // 액터에 데이터 세팅하기 전 컴포넌트 초기화 단계
        public virtual void OnActorCreated() { }
        // 컴포넌트 사용 세팅 단계
        public virtual void OnInitialize() { }
        // 매 프레임 업데이트
        public virtual void OnPreUpdateFrame(float deltaTime) { }
        public virtual void OnUpdateFrame(float deltaTime) { }
        public virtual void OnAfterUpdateFrame(float deltaTime) { }
        // 액터 풀로 반환될 때 (제거될 때, 액터 사라질 때 뭔가 날려줘야 하는 처리들)
        public virtual void OnRelease() { }

        // 액터가 텔레포트 되었을 때
        public virtual void OnTeleport(Vector3 position) { }

        public ActorBase _ownerActor
        {
            get
            {
                return _ownerActorInner;
            }

            set
            {
                DebugUtill.Assert(_ownerActorInner == null, "액터 컴포넌트 소유자 세팅 중복 오류!!!");
                _ownerActorInner = value;
            }
        }
        private ActorBase _ownerActorInner = null;

#if UNITY_EDITOR
        public virtual void OnDrawGizmos() { }
#endif
    }
}