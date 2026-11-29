using System;
using System.Collections.Generic;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Core;
using VRC.SDKBase;
using VRC.Udon;

namespace PaulKoiPlayer.AdapterEditor
{
  internal sealed class PaulKoiAdapterWorldUrls : IProcessSceneWithReport
  {
    private const string WorldParameter = "__world";
    private const string UrlVariable = "_urlPrefix";
    public int callbackOrder => -90001;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
      if (!scene.IsValid() || !scene.isLoaded) return;
      string worldId = GetWorldId(scene);
      var urls = new List<(UdonSharpBehaviour Helper, UdonBehaviour Backing, string Prefix)>();
      foreach (GameObject root in scene.GetRootGameObjects())
      {
        foreach (UdonSharpBehaviour helper in root.GetComponentsInChildren<UdonSharpBehaviour>(true))
        {
          if (helper == null || !IsAdapterHelper(helper) || IsEditorOnly(helper.transform)) continue;
          UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(helper);
          // On a scene build clone, the backing Udon table contains the saved URL even if its proxy differs.
          VRCUrl url = backing != null && backing.publicVariables.TryGetVariableValue(UrlVariable, out VRCUrl savedUrl)
            ? savedUrl
            : helper.GetProgramVariable(UrlVariable) as VRCUrl;
          urls.Add((helper, backing, url?.Get()));
        }
      }

      foreach (var entry in urls)
      {
        string prefix = WithWorldId(entry.Prefix, worldId);
        if (prefix == null) continue;
        var url = new VRCUrl(prefix);
        entry.Helper.SetProgramVariable(UrlVariable, url);
        entry.Backing?.publicVariables.TrySetVariableValue(UrlVariable, url);
      }
    }

    private static bool IsAdapterHelper(UdonSharpBehaviour helper)
    {
      string typeName = helper.GetType().FullName;
      return typeName == "IwaBiliDanmakuV3.IwaBiliUrlPrefixHelper3" ||
             typeName == "VizVidBiliDanmakuV3.VizVidBiliUrlPrefixHelper3";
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
