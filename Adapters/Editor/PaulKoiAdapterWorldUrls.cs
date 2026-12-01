using System;
using System.Collections.Generic;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Core;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;

namespace PaulKoiPlayer.AdapterEditor
{
  internal sealed class PaulKoiAdapterWorldUrls : IProcessSceneWithReport
  {
    private const string WorldParameter = "__world";
    private const string UrlVariable = "_urlPrefix";
    private const string TabletHelper = "YamaBiliDanmakuTabletV3.YamaBiliTabletUrlPrefixHelper3";
    public int callbackOrder => -90001;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
      if (!scene.IsValid() || !scene.isLoaded) return;
      string worldId = GetWorldId(scene);
      foreach (GameObject root in scene.GetRootGameObjects())
      {
        foreach (UdonSharpBehaviour helper in root.GetComponentsInChildren<UdonSharpBehaviour>(true))
        {
          if (helper == null || !IsAdapterHelper(helper) || IsEditorOnly(helper.transform)) continue;
          UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(helper);
          using var serialized = new SerializedObject(helper);
          bool tablet = helper.GetType().FullName == TabletHelper;
          RestorePrefix(serialized, backing, worldId, !tablet);
          if (tablet)
          {
            RepairInput(serialized, helper, backing, "_topUrlInputField", "ApplyPrefixToTopInput");
            RepairInput(serialized, helper, backing, "_bottomUrlInputField", "ApplyPrefixToBottomInput");
          }
          else
          {
            RepairInput(serialized, helper, backing, "_addressUrlInputField", "ApplyPrefixToEmptyField");
          }
        }
      }
    }

    private static void RestorePrefix(SerializedObject serialized, UdonBehaviour backing, string worldId, bool stampWorld)
    {
      SerializedProperty url = serialized.FindProperty(UrlVariable)?.FindPropertyRelative("url");
      if (url == null) return;
      string prefix = url.stringValue;
      // Legacy scenes may have a value only in Udon's variable table. Restore it before UdonSharp copies the proxy.
      if (string.IsNullOrEmpty(prefix) && backing != null &&
          backing.publicVariables.TryGetVariableValue(UrlVariable, out VRCUrl saved) && saved != null)
        prefix = saved.Get();
      if (string.IsNullOrEmpty(prefix)) return;

      string effectivePrefix = stampWorld ? WithWorldId(prefix, worldId) : prefix;
      if (url.stringValue != effectivePrefix)
      {
        url.stringValue = effectivePrefix;
        serialized.ApplyModifiedPropertiesWithoutUndo();
      }
      backing?.publicVariables.TrySetVariableValue(UrlVariable, new VRCUrl(effectivePrefix));
    }

    private static void RepairInput(SerializedObject serialized, UdonSharpBehaviour helper, UdonBehaviour backing,
      string field, string eventName)
    {
      SerializedProperty property = serialized.FindProperty(field);
      if (property == null) return;
      var input = property.objectReferenceValue as VRCUrlInputField;
      if (input == null && backing != null &&
          backing.publicVariables.TryGetVariableValue(field, out VRCUrlInputField savedInput) && savedInput != null)
      {
        input = savedInput;
        property.objectReferenceValue = input;
        serialized.ApplyModifiedPropertiesWithoutUndo();
      }
      PaulKoiPrefixInputEvents.Wire(input, helper, eventName, repairOnly: true);
    }

    private static bool IsAdapterHelper(UdonSharpBehaviour helper)
    {
      string typeName = helper.GetType().FullName;
      return typeName == "IwaBiliDanmakuV3.IwaBiliUrlPrefixHelper3" ||
             typeName == "VizVidBiliDanmakuV3.VizVidBiliUrlPrefixHelper3" ||
             typeName == TabletHelper;
    }

    internal static string GetWorldId(Scene scene)
    {
      foreach (GameObject root in scene.GetRootGameObjects())
      {
        foreach (PipelineManager manager in root.GetComponentsInChildren<PipelineManager>(true))
        {
          if (manager == null || IsEditorOnly(manager.transform)) continue;
          string id = manager.blueprintId;
          if (!string.IsNullOrEmpty(id) && id.StartsWith("wrld_", StringComparison.OrdinalIgnoreCase) &&
              Guid.TryParseExact(id.Substring(5), "D", out Guid worldGuid))
          {
            return "wrld_" + worldGuid.ToString("D");
          }
        }
      }
      return "";
    }

    internal static bool IsEditorOnly(Transform current)
    {
      while (current != null)
      {
        if (current.CompareTag("EditorOnly")) return true;
        current = current.parent;
      }
      return false;
    }

    internal static string WithWorldId(string prefix, string worldId)
    {
      if (!Uri.TryCreate(prefix, UriKind.Absolute, out Uri uri) ||
          (uri.Scheme != "http" && uri.Scheme != "https") || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 ||
          (uri.AbsolutePath != "/player/" && uri.AbsolutePath != "/player"))
      {
        return prefix;
      }

      string[] fields = uri.Query.TrimStart('?').Split('&');
      if (fields[fields.Length - 1] != "url=") return prefix;

      var parts = new List<string>();
      if (!string.IsNullOrEmpty(worldId)) parts.Add(WorldParameter + "=" + worldId);
      foreach (string field in fields)
      {
        if (field.Length == 0) continue;
        int equals = field.IndexOf('=');
        string name = Uri.UnescapeDataString(equals < 0 ? field : field.Substring(0, equals));
        if (name != WorldParameter) parts.Add(field);
      }
      return uri.GetLeftPart(UriPartial.Path) + "?" + string.Join("&", parts);
    }
  }
}
