namespace GameFramework
{
    public abstract class SkillProcessorBase
    {
        private static uint _nextProcessorID = 1;

        public SkillInfo _skillInfo { get; private set; } = null;
        protected ActorBase _actor { get; private set; } = null;
        public uint _processorID { get; private set; }

        public virtual void OnProcessorCreated(ActorBase actor, SkillInfo skillInfo)
        {
            _actor = actor;
            _skillInfo = skillInfo;
            _processorID = _nextProcessorID++;
        }

        public abstract void Initialize();
        public abstract void OnUpdateProcessor(float deltaTime);
        public abstract void OnProcessorEnd();

        public static SkillProcessorBase CreateSkillProcessor(SkillProcessorType processorType)
        {
            switch (processorType)
            {
                case SkillProcessorType.None:
                    return new SkillProcessorNone();
                default:
                    DebugUtill.Assert(false, "알 수 없는 스킬 프로세서 타입입니다.");
                    return null;
            }
        }
    }

    public class SkillProcessorNone : SkillProcessorBase
    {
        public override void Initialize()
        {
        }

        public override void OnUpdateProcessor(float deltaTime)
        {
        }

        public override void OnProcessorEnd()
        {
        }
    }
}