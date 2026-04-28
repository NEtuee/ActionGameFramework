using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GameFramework.SequencerEditor;

namespace GameFramework
{
	[InitializeOnLoad]
	internal static class NarrativeSequenceEditorBridge
	{
		private sealed class Session
		{
			public NarrativeAsset NarrativeAsset = null;
			public string NodeId = string.Empty;
			public SequenceAsset EditorSequenceAsset = null;
			public Action OnChanged = null;
		}

		private static readonly List<Session> s_sessions = new List<Session>();

		static NarrativeSequenceEditorBridge()
		{
			EditorApplication.update += OnEditorUpdate;
		}

		public static void Open(NarrativeAsset narrativeAsset, NarrativePlaySequenceNode node, Action onChanged)
		{
			if (narrativeAsset == null || node == null)
				return;

			if (node._sequenceData == null)
				node._sequenceData = new NarrativeSequenceData();

			node._sequenceData.EnsureNarrativeSequenceType();

			Session session = FindSession(narrativeAsset, node._nodeId);
			if (session == null)
			{
				session = new Session();
				session.NarrativeAsset = narrativeAsset;
				session.NodeId = node._nodeId;
				session.EditorSequenceAsset = node._sequenceData.CreateEditorSequenceAsset();
				s_sessions.Add(session);
			}

			session.OnChanged = onChanged;
			SequenceEditorWindow.OpenWindow(session.EditorSequenceAsset);
		}

		private static void OnEditorUpdate()
		{
			for (int i = s_sessions.Count - 1; i >= 0; i--)
			{
				Session session = s_sessions[i];
				if (session == null || session.EditorSequenceAsset == null || session.NarrativeAsset == null)
				{
					CloseSession(i);
					continue;
				}

				NarrativePlaySequenceNode node = session.NarrativeAsset.FindNode(session.NodeId) as NarrativePlaySequenceNode;
				if (node == null)
				{
					CloseSession(i);
					continue;
				}

				if (EditorUtility.IsDirty(session.EditorSequenceAsset))
				{
					node._sequenceData.ApplyFromSequenceAsset(session.EditorSequenceAsset);
					EditorUtility.SetDirty(session.NarrativeAsset);
					EditorUtility.ClearDirty(session.EditorSequenceAsset);
					session.OnChanged?.Invoke();
				}

				if (SequenceEditorWindow.IsEditingSequence(session.EditorSequenceAsset) == false)
					CloseSession(i);
			}
		}

		private static Session FindSession(NarrativeAsset narrativeAsset, string nodeId)
		{
			for (int i = 0; i < s_sessions.Count; i++)
			{
				Session session = s_sessions[i];
				if (session == null)
					continue;
				if (session.NarrativeAsset != narrativeAsset)
					continue;
				if (string.Equals(session.NodeId, nodeId, StringComparison.Ordinal) == false)
					continue;

				return session;
			}

			return null;
		}

		private static void CloseSession(int sessionIndex)
		{
			Session session = s_sessions[sessionIndex];
			s_sessions.RemoveAt(sessionIndex);
			if (session?.EditorSequenceAsset != null)
				UnityEngine.Object.DestroyImmediate(session.EditorSequenceAsset);
		}
		}
}
