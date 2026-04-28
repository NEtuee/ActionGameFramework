#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEditor;
using System.Diagnostics;

namespace GameFramework
{
    public static class DebugUtill
    {
        public static bool Assert(bool condition, object errorLog, params System.Object[] errorArgs)
        {
            if (condition)
                return true;

            StackFrame stackFrame = new System.Diagnostics.StackTrace(true).GetFrame(1);
            string resultString = string.Format("{0}\n\n{1} ({2})", string.Format(errorLog.ToString(), errorArgs), stackFrame.GetFileName(), stackFrame.GetFileLineNumber());

            CustomDialog.ShowCustomDialog("Assert", resultString, "OK", "AssertTitle.png");

            UnityEngine.Debug.Break();
            throw new System.Exception(resultString);
        }

        public static void DebugDrawCapsuleCast2D()
        {

        }
    }

    public class CustomDialog : EditorWindow
    {
        public Texture2D customImage;
        public string titleText = "Custom Dialog Title";
        public string messageText = "Custom Dialog Message";
        public string buttonText = "OK";

        public static void ShowCustomDialog(string title, string message, string buttonLabel, string imageTitle)
        {
            CustomDialog window = (CustomDialog)EditorWindow.GetWindow(typeof(CustomDialog));
            window.titleContent = new GUIContent(title);
            window.minSize = new Vector2(750, 220);
            window.maxSize = new Vector2(750, 250);
            window.customImage = AssetDatabase.LoadAssetAtPath("Assets/Editor Default Resources/" + imageTitle, typeof(Texture2D)) as Texture2D;
            window.messageText = message;
            window.buttonText = buttonLabel;

            window.Show();
        }

        private void OnGUI()
        {
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            GUILayout.Label(customImage, GUILayout.Width(170), GUILayout.Height(170));

            GUILayout.Space(10);
            GUIStyle labelStyle = new GUIStyle(EditorStyles.wordWrappedLabel);
            labelStyle.fontSize = 12;

            EditorGUILayout.LabelField(messageText, labelStyle);

            GUILayout.Space(10);
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();

            bool buttonTriggered = false;
            if (focusedWindow == this && Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.Escape))
            {
                buttonTriggered = true;

                GUIUtility.keyboardControl = 0;
                GUI.FocusControl(null);
                GUILayoutUtility.GetLastRect();
                GUIUtility.hotControl = GUIUtility.GetControlID(FocusType.Passive);
                Event.current.Use();
            }

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (buttonTriggered || GUILayout.Button(buttonText, GUILayout.Width(100f), GUILayout.Height(30f)))
                this.Close();

            GUILayout.Space(10f);


            GUILayout.EndHorizontal();

            GUILayout.Space(10);
        }
    }
}
#endif


