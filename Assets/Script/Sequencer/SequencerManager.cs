using System.Collections.Generic;
using UnityEngine;

namespace GameFramework
{
    public sealed class SequencerManager
    {
        private readonly List<SequencerPlayer> _activePlayers = new List<SequencerPlayer>();
        private readonly List<SequencerPlayer> _activeGlobalPlayers = new List<SequencerPlayer>();
        private readonly Dictionary<int, List<SequencerPlayer>> _activeRoomPlayers = new Dictionary<int, List<SequencerPlayer>>();
        private readonly List<SequencerPlayer> _playersToRemove = new List<SequencerPlayer>();

        public IReadOnlyList<SequencerPlayer> ActivePlayers => _activePlayers;
        public IReadOnlyList<SequencerPlayer> ActiveGlobalPlayers => _activeGlobalPlayers;

        public void Initialize()
        {
            _activePlayers.Clear();
            _activeGlobalPlayers.Clear();
            _activeRoomPlayers.Clear();
            _playersToRemove.Clear();
        }

        public SequencerPlayer PlaySequence(SequenceAsset sequenceAsset, SequencePlaybackRequest playbackRequest = null)
        {
            if (sequenceAsset == null)
                return null;

            SequencerPlayer player = new SequencerPlayer(sequenceAsset, playbackRequest);
            player.Play();
            _activePlayers.Add(player);
            AddPlayerToScopedList(player);
            return player;
        }

        public SequencerPlayer PlaySequence(
            SequenceAsset sequenceAsset,
            GameObject ownerObject = null,
            Transform ownerTransform = null,
            bool? loop = null,
            bool useUnscaledTime = false,
            float playSpeed = 1f)
        {
            bool resolvedLoop = ResolveDefaultLoop(sequenceAsset, loop);
            SequencePlaybackRequest playbackRequest = ownerObject != null || ownerTransform != null
                ? SequencePlaybackRequest.CreateInvocation(ownerObject, ownerTransform, loop: resolvedLoop, useUnscaledTime: useUnscaledTime, playSpeed: playSpeed)
                : SequencePlaybackRequest.CreateGlobal(loop: resolvedLoop, useUnscaledTime: useUnscaledTime, playSpeed: playSpeed);
            return PlaySequence(sequenceAsset, playbackRequest);
        }

        public SequencerPlayer PlayGlobalSequence(
            SequenceAsset sequenceAsset,
            SequenceBindingSet globalBindings = null,
            bool? loop = null,
            bool useUnscaledTime = false,
            float playSpeed = 1f)
        {
            bool resolvedLoop = ResolveDefaultLoop(sequenceAsset, loop);
            return PlaySequence(sequenceAsset, SequencePlaybackRequest.CreateGlobal(globalBindings, resolvedLoop, useUnscaledTime, playSpeed));
        }

        public SequencerPlayer PlayRoomSequence(
            SequenceAsset sequenceAsset,
            int roomId,
            object roomContext = null,
            SequenceBindingSet globalBindings = null,
            SequenceBindingSet roomBindings = null,
            bool? loop = null,
            bool useUnscaledTime = false,
            float playSpeed = 1f)
        {
            bool resolvedLoop = ResolveDefaultLoop(sequenceAsset, loop);
            SequenceBindingSet resolvedRoomBindings = ResolveRoomBindings(sequenceAsset, roomId, roomContext, roomBindings);
            return PlaySequence(sequenceAsset, SequencePlaybackRequest.CreateRoom(roomId, roomContext, globalBindings, resolvedRoomBindings, resolvedLoop, useUnscaledTime, playSpeed));
        }

        private static bool ResolveDefaultLoop(SequenceAsset sequenceAsset, bool? loop)
        {
            if (loop.HasValue)
                return loop.Value;

            return sequenceAsset != null && sequenceAsset._loop;
        }

        private static SequenceBindingSet ResolveRoomBindings(SequenceAsset sequenceAsset, int roomId, object roomContext, SequenceBindingSet roomBindings)
        {
            WorldMapManager worldMapManager = GameMaster.Instance?._worldMapManager;
            if (worldMapManager == null)
                return roomBindings;

            return worldMapManager.BuildPlaybackRoomSequenceBindings(sequenceAsset, roomId, roomContext, roomBindings);
        }

        public bool RemovePlayer(SequencerPlayer player, bool stop = true)
        {
            if (player == null)
                return false;

            if (!_activePlayers.Remove(player))
                return false;

            RemovePlayerFromScopedList(player);

            if (stop)
                player.Stop();

            return true;
        }

        public bool StopPlayer(SequencerPlayer player)
        {
            return RemovePlayer(player, true);
        }

        public void StopAll()
        {
            for (int i = 0; i < _activePlayers.Count; i++)
            {
                _activePlayers[i]?.Stop();
            }

            _activePlayers.Clear();
            _activeGlobalPlayers.Clear();
            _activeRoomPlayers.Clear();
            _playersToRemove.Clear();
        }

        public void StopGlobalSequences()
        {
            StopPlayers(_activeGlobalPlayers);
            _activeGlobalPlayers.Clear();
        }

        public void StopRoomSequences(int roomId)
        {
            if (_activeRoomPlayers.TryGetValue(roomId, out List<SequencerPlayer> roomPlayers) == false)
                return;

            StopPlayers(roomPlayers);
            _activeRoomPlayers.Remove(roomId);
        }

        public bool TryGetRoomPlayers(int roomId, out IReadOnlyList<SequencerPlayer> roomPlayers)
        {
            if (_activeRoomPlayers.TryGetValue(roomId, out List<SequencerPlayer> playerList) && playerList.Count > 0)
            {
                roomPlayers = playerList;
                return true;
            }

            roomPlayers = null;
            return false;
        }

        public void OnUpdateFrame(float scaledDeltaTime, float unscaledDeltaTime)
        {
            if (_activePlayers.Count == 0)
                return;

            _playersToRemove.Clear();

            for (int i = 0; i < _activePlayers.Count; i++)
            {
                SequencerPlayer player = _activePlayers[i];
                if (player == null)
                {
                    _playersToRemove.Add(player);
                    continue;
                }

                if (player.IsStopped)
                {
                    _playersToRemove.Add(player);
                    continue;
                }

                double deltaTime = player.UseUnscaledTime ? unscaledDeltaTime : scaledDeltaTime;
                player.OnUpdateFrame(deltaTime);

                if (player.IsCompleted)
                    _playersToRemove.Add(player);
            }

            for (int i = 0; i < _playersToRemove.Count; i++)
            {
                SequencerPlayer player = _playersToRemove[i];
                _activePlayers.Remove(player);
                RemovePlayerFromScopedList(player);
            }

            _playersToRemove.Clear();
        }

        private void AddPlayerToScopedList(SequencerPlayer player)
        {
            if (player == null)
                return;

            switch (player.PlaybackScope)
            {
                case SequencePlaybackScope.Room:
                    AddRoomPlayer(player.RoomId, player);
                    return;
                case SequencePlaybackScope.Global:
                    _activeGlobalPlayers.Add(player);
                    return;
                default:
                    return;
            }
        }

        private void RemovePlayerFromScopedList(SequencerPlayer player)
        {
            if (player == null)
                return;

            switch (player.PlaybackScope)
            {
                case SequencePlaybackScope.Room:
                    RemoveRoomPlayer(player.RoomId, player);
                    return;
                case SequencePlaybackScope.Global:
                    _activeGlobalPlayers.Remove(player);
                    return;
                default:
                    return;
            }
        }

        private void AddRoomPlayer(int roomId, SequencerPlayer player)
        {
            if (roomId < 0 || player == null)
                return;

            if (_activeRoomPlayers.TryGetValue(roomId, out List<SequencerPlayer> roomPlayers) == false)
            {
                roomPlayers = new List<SequencerPlayer>();
                _activeRoomPlayers.Add(roomId, roomPlayers);
            }

            roomPlayers.Add(player);
        }

        private void RemoveRoomPlayer(int roomId, SequencerPlayer player)
        {
            if (roomId < 0 || player == null)
                return;
            if (_activeRoomPlayers.TryGetValue(roomId, out List<SequencerPlayer> roomPlayers) == false)
                return;

            roomPlayers.Remove(player);
            if (roomPlayers.Count == 0)
                _activeRoomPlayers.Remove(roomId);
        }

        private void StopPlayers(List<SequencerPlayer> players)
        {
            if (players == null || players.Count == 0)
                return;

            for (int i = players.Count - 1; i >= 0; i--)
            {
                RemovePlayer(players[i], true);
            }
        }
    }
}