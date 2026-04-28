using UnityEngine;
using System.Collections.Generic;
using System;

namespace GameFramework
{

public class GameEventRegistryCore
{
    public class GameEventRegistryBase
    {
        private struct GameEventEntry : IComparable<GameEventEntry>
        {
            public int _priority;
            public uint _processorID;
            public GameEventDataBase _gameEvent;
    
            public int CompareTo(GameEventEntry other)
            {
                return other._priority.CompareTo(_priority);
            }
        }
    
        private List<GameEventEntry> _events = new List<GameEventEntry>();
        private readonly List<GameEventEntry> _executeBuffer = new List<GameEventEntry>();
    
        public void Initialize()
        {
            _events.Clear();
        }
    
        public virtual void RegisterEvent(uint processorID, GameEventDataBase gameEvent)
        {
            if (gameEvent == null)
                return;

            int priority = gameEvent._eventPriority;
            var entry = new GameEventEntry { _priority = priority, _processorID = processorID, _gameEvent = gameEvent };
    
            int index = _events.BinarySearch(entry);
            if (index < 0) 
                index = ~index;
            
            _events.Insert(index, entry);
        }
        
        public void RemoveEvent(uint processorID, GameEventDataBase gameEvent)
        {
            _events.RemoveAll(e => e._processorID == processorID && e._gameEvent == gameEvent);
        }
        
        public void ExecuteAll(ActorBase actor, in EventExecutionDesc source)
        {
            if (_events.Count == 0)
                return;

            _executeBuffer.Clear();
            _executeBuffer.AddRange(_events);

            for (int i = 0; i < _executeBuffer.Count; i++)
            {
                var entry = _executeBuffer[i];
                if (entry._gameEvent == null)
                    continue;

                entry._gameEvent.ExecuteEvent(actor, in source);
            }
        }
    }

    private Dictionary<uint, GameEventRegistryBase> _eventRegistries = new Dictionary<uint, GameEventRegistryBase>();

    public void Initialize()
    {
        foreach(var registry in _eventRegistries.Values)
        {
            registry.Initialize();
        }
    }

    public void RegisterEventRegistry(uint registryID)
    {
        if(_eventRegistries.ContainsKey(registryID))
        {
            DebugUtill.Assert(false, $"이미 등록된 Event Registry ID 입니다! ID: {registryID}");
            return;
        }

        _eventRegistries.Add(registryID, new GameEventRegistryBase());
    }

    public void ApplySkill(uint processorID, SkillInfo skillInfo)
    {
        ForEachSkillEvent(processorID, skillInfo, static (registry, id, gameEvent) => registry.RegisterEvent(id, gameEvent));
    }

    public void UnapplySkill(uint processorID, SkillInfo skillInfo)
    {
        ForEachSkillEvent(processorID, skillInfo, static (registry, id, gameEvent) => registry.RemoveEvent(id, gameEvent));
    }

    private void ForEachSkillEvent(uint processorID, SkillInfo skillInfo, Action<GameEventRegistryBase, uint, GameEventDataBase> action)
    {
        if(skillInfo == null || skillInfo._skillEvents == null || action == null)
            return;

        for(int i = 0; i < skillInfo._skillEvents.Length; i++)
        {
            uint registryID = skillInfo._skillEvents[i]._registryID;
            GameEventDataBase[] gameEvents = skillInfo._skillEvents[i]._gameEventDatas;
            if(gameEvents == null)
                continue;

            var registry = GetEventRegistry(registryID);
            if(registry == null)
                continue;

            for(int j = 0; j < gameEvents.Length; j++)
            {
                GameEventDataBase gameEvent = gameEvents[j];
                if (gameEvent == null)
                    continue;

                action(registry, processorID, gameEvent);
            }
        }
    }

    private GameEventRegistryBase GetEventRegistry(uint registryID)
    {
        if(_eventRegistries.TryGetValue(registryID, out var registry))
            return registry;

        return null;
    }

    public void ExecuteEvents(uint registryID, ActorBase actor, in EventExecutionDesc source)
    {
        var registry = GetEventRegistry(registryID);
        if(registry == null)
            return;

        registry.ExecuteAll(actor, in source);
    }
}
} 