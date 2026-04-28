using System;
using System.Collections.Generic;
using System.Xml;
using UnityEditor;

namespace GameFramework
{
	internal static class NarrativeGameEventNodeEditorUtility
	{
		public static bool TryParseAllNodes(NarrativeAsset narrativeAsset, bool showDialogs)
		{
			if (narrativeAsset == null || narrativeAsset.Nodes == null)
				return true;

			for (int i = 0; i < narrativeAsset.Nodes.Length; i++)
			{
				if (narrativeAsset.Nodes[i] is NarrativeExecuteGameEventNode gameEventNode == false)
					continue;

				if (TryParseNode(gameEventNode, narrativeAsset, showDialogs) == false)
					return false;
			}

			return true;
		}

		public static bool TryParseNode(NarrativeExecuteGameEventNode node, NarrativeAsset narrativeAsset, bool showDialogs)
		{
			if (node == null)
				return true;

			string xmlText = node._gameEventXml;
			if (string.IsNullOrWhiteSpace(xmlText))
			{
				node.SetGameEventData(null);
				node._gameEventParseError = string.Empty;
				return true;
			}

			try
			{
				XmlDocument document = new XmlDocument();
				document.LoadXml(WrapXmlForSingleNode(xmlText));

				XmlNode eventNode = GetSingleElementNode(document);
				if (eventNode == null)
					throw new InvalidOperationException("하나의 XML element node만 입력할 수 있습니다.");

				ActionGameEventData actionGameEventData = XMLHelper.ParseGameEvent(eventNode);
				if (actionGameEventData == null || actionGameEventData._gameEventData == null)
					throw new InvalidOperationException("GameEvent XML 파싱에 실패했습니다.");

				node.SetGameEventData(actionGameEventData._gameEventData);
				node._gameEventParseError = string.Empty;
				EditorUtility.SetDirty(narrativeAsset);
				return true;
			}
			catch (Exception e)
			{
				node.SetGameEventData(null);
				node._gameEventParseError = e.Message;
				EditorUtility.SetDirty(narrativeAsset);

				if (showDialogs)
				{
					EditorUtility.DisplayDialog(
						"Invalid Narrative Game Event XML",
						$"Node '{node.GetDisplayName()}' could not be parsed.\n\n{e.Message}",
						"OK");
				}

				return false;
			}
		}

		private static XmlNode GetSingleElementNode(XmlDocument document)
		{
			XmlNode rootNode = document.DocumentElement;
			if (rootNode == null)
				return null;

			XmlNode elementNode = null;
			for (int i = 0; i < rootNode.ChildNodes.Count; i++)
			{
				XmlNode childNode = rootNode.ChildNodes[i];
				if (childNode.NodeType != XmlNodeType.Element)
					continue;

				if (elementNode != null)
					return null;

				elementNode = childNode;
			}

			return elementNode;
		}

		private static string WrapXmlForSingleNode(string xmlText)
		{
			if (string.IsNullOrWhiteSpace(xmlText))
				return "<Root />";

			string trimmedText = xmlText.TrimStart();
			if (trimmedText.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase))
			{
				int declarationEndIndex = trimmedText.IndexOf("?>", StringComparison.OrdinalIgnoreCase);
				if (declarationEndIndex >= 0)
				{
					int declarationOffset = xmlText.IndexOf(trimmedText, StringComparison.Ordinal);
					int declarationLength = declarationOffset + declarationEndIndex + 2;
					string declaration = xmlText.Substring(0, declarationLength);
					string body = xmlText.Substring(declarationLength);
					return declaration + "<Root>" + body + "</Root>";
				}
			}

			return "<Root>" + xmlText + "</Root>";
		}
	}

	internal sealed class NarrativeAssetSaveProcessor : AssetModificationProcessor
	{
		private static string[] OnWillSaveAssets(string[] paths)
		{
			if (paths == null || paths.Length == 0)
				return paths;

			List<string> filteredPaths = new List<string>(paths.Length);
			for (int i = 0; i < paths.Length; i++)
			{
				string path = paths[i];
				NarrativeAsset narrativeAsset = AssetDatabase.LoadAssetAtPath<NarrativeAsset>(path);
				if (narrativeAsset == null)
				{
					filteredPaths.Add(path);
					continue;
				}

				if (NarrativeGameEventNodeEditorUtility.TryParseAllNodes(narrativeAsset, true) == false)
					continue;

				filteredPaths.Add(path);
			}

			return filteredPaths.ToArray();
		}
	}
}
