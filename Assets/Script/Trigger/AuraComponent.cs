using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public sealed class AuraComponent : TriggerComponent
    {
        [Header("Aura")]
        [SerializeField] private string _skillKey = string.Empty;

        private readonly HashSet<ActorID> _appliedActorIds = new HashSet<ActorID>();
        private string _cachedSkillKey = string.Empty;
        private SkillInfo _cachedSkillInfo = null;

        private void OnEnable()
        {
            OnEnter += HandleEnter;
            OnExit += HandleExit;
        }

        private void OnDisable()
        {
            OnEnter -= HandleEnter;
            OnExit -= HandleExit;

            if (!Application.isPlaying)
            {
                _appliedActorIds.Clear();
                return;
            }

            if (GameMaster.IsQuitting)
                return;

            ClearAppliedSkills();
        }

        private void HandleEnter(ActorBase actor, uint triggerKey, SweepContactResult2D contact)
        {
            if (!Application.isPlaying)
                return;

            if (actor == null)
                return;

            SkillInfo skillInfo = ResolveSkillInfo();
            if (skillInfo == null)
                return;

            if (_appliedActorIds.Contains(actor._actorId))
                return;

            SkillActorComponent skillComponent = actor.GetActorComponent<SkillActorComponent>();
            if (skillComponent == null)
                return;

            if (skillComponent.HasSkill(skillInfo))
                return;

            if (!skillComponent.ApplySkillFromSource(OwnerActor, skillInfo, new SkillApplySource(SkillApplySourceType.Direct)))
                DebugUtill.Assert(false, "스킬 중복은 허용하지 않음");
            _appliedActorIds.Add(actor._actorId);
        }

        private void HandleExit(ActorBase actor, uint triggerKey, SweepContactResult2D contact)
        {
            if (!Application.isPlaying)
                return;

            if (actor == null)
                return;

            if (_appliedActorIds.Contains(actor._actorId) == false)
                return;

            _appliedActorIds.Remove(actor._actorId);

            SkillInfo skillInfo = ResolveSkillInfo();
            if (skillInfo == null)
                return;

            SkillActorComponent skillComponent = actor.GetActorComponent<SkillActorComponent>();
            if (skillComponent == null)
                return;

            if (skillComponent.HasSkill(skillInfo) && !skillComponent.ReleaseSkillFromSource(skillInfo, new SkillApplySource(SkillApplySourceType.Direct)))
                DebugUtill.Assert(false, "적용되지 않은 스킬 삭제 처리 요청. 코드 버그");
        }

        private void ClearAppliedSkills()
        {
            if (_appliedActorIds.Count == 0)
                return;

            GameMaster master = GameMaster.InstanceOrNull;
            if (master == null || master._actorManager == null)
            {
                _appliedActorIds.Clear();
                return;
            }

            SkillInfo skillInfo = ResolveSkillInfo();
            foreach (var actorId in _appliedActorIds)
            {
                ActorBase actor = master._actorManager.GetActorById(actorId);
                if (actor == null)
                    continue;

                SkillActorComponent skillComponent = actor.GetActorComponent<SkillActorComponent>();
                if (skillComponent == null)
                    continue;

                if (skillInfo != null && skillComponent.HasSkill(skillInfo) && !skillComponent.ReleaseSkillFromSource(skillInfo, new SkillApplySource(SkillApplySourceType.Direct)))
                    DebugUtill.Assert(false, "적용되지 않은 스킬 삭제 처리 요청. 코드 버그");
            }

            _appliedActorIds.Clear();
        }

        private SkillInfo ResolveSkillInfo()
        {
            if (string.IsNullOrEmpty(_skillKey))
                return null;

            if (_cachedSkillInfo != null && _cachedSkillKey == _skillKey)
                return _cachedSkillInfo;

            GameMaster master = GameMaster.InstanceOrNull;
            if (master == null || master._skillInfoData == null)
                return null;

            _cachedSkillInfo = master._skillInfoData.FindSkillInfo(_skillKey);
            _cachedSkillKey = _skillKey;

            return _cachedSkillInfo;
        }
    }
}
