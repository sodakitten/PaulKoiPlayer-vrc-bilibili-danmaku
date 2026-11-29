using PaulKoiPlayer.AdapterEditor;
﻿using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;
using HoshinoLabs.IwaSync3.Udon;

namespace IwaBiliDanmakuV3.Editor
{
  public static class IwaBiliDanmakuRigBuilder3
  {
    private const int PoolSize = 96;
    private const float CanvasWidth = 2875f;
    private const float CanvasHeight = 1600f;
    private const float CanvasLocalX = -0.005f;
    private const float CanvasLocalY = 1.001f;
    private const float CanvasLocalZ = -0.02f;
    private const string DefaultUrlPrefix = "https://danmaku.paulkoishi.com/player/?url=";
    private const string DefaultPrefabPath = "Assets/IwaBiliDanmakuV3/Prefabs/Bili Danmaku Module.prefab";
    private const string OutlineMaterialPath = "Assets/IwaBiliDanmakuV3/Materials/Bili Danmaku TMP Outline.mat";
    private const string ButtonMaterialPath = "Assets/IwaBiliDanmakuV3/Materials/Bili Danmaku UI Button.mat";
    private const string MirrorReadableShaderName = "IwaBiliDanmaku/TMP Mirror Readable";
    private const string ButtonShaderName = "IwaBiliDanmaku/UI Button";
    private const string ControlsCanvasName = "Danmaku Controls Canvas";
    private const float ControlsWidth = 260f;
    private const float ControlsHeight = 160f;
    private const float ControlsPadding = 12f;
    private const float ControlButtonWidth = 236f;
    private const float ControlButtonHeight = 40f;
    private const float ControlsLocalZ = -8f;
    private const float DefaultOutlineWidth = 0.11f;
    private const float DefaultOutlineAlpha = 0.7f;
    private const float DefaultFaceDilate = 0.012f;
    private const float DefaultWeightNormal = 0f;
    private const float DefaultWeightBold = 0.28f;
    private const float DefaultUnderlayDilate = 0.16f;
    private const float DefaultUnderlaySoftness = 0.03f;

    [MenuItem("Tools/PaulKoiPlayer/Install Danmaku/iwaSync3")]
    public static void CreateRig()
    {
      GameObject selected = Selection.activeGameObject;
      if (!PaulKoiAdapterInstallation.CanInstall(selected))
      {
        EditorUtility.DisplayDialog("PaulKoiPlayer", "Select a iwaSync3 scene object in Edit Mode.", "OK");
        return;
      }

      IwaBiliDanmakuModule3 selectedModule = selected.GetComponentInParent<IwaBiliDanmakuModule3>(true);
      if (selectedModule != null)
      {
        PaulKoiAdapterInstallation.Select(selectedModule.gameObject);
        return;
      }

      VideoCore core = FindTargetVideoCore();
      if (core == null)
      {
        EditorUtility.DisplayDialog("PaulKoiPlayer", "Select a single iwaSync3 player, or a display in a scene with one iwaSync3 player.", "OK");
        return;
      }

      Transform parent = ResolveRigParent(core) ?? core.transform;
      foreach (Transform child in parent)
      {
        IwaBiliDanmakuModule3 existing = child.GetComponent<IwaBiliDanmakuModule3>();
        if (existing != null && existing.GetProgramVariable("_core") == (object)core)
        {
          PaulKoiAdapterInstallation.Select(child.gameObject);
          return;
        }
      }

      PaulKoiAdapterInstallation.Install(() => BuildRig(core, parent), typeof(IwaBiliDanmakuModule3), typeof(IwaBiliUrlPrefixHelper3));
    }

    [MenuItem("Tools/PaulKoiPlayer/Install Danmaku/iwaSync3", true)]
    private static bool ValidateInstall()
    {
      return PaulKoiAdapterInstallation.CanInstall(Selection.activeGameObject);
    }

    [MenuItem("Tools/PaulKoiPlayer/Advanced/iwaSync3/Save Selected Bili Danmaku Module As Prefab", false, 2001)]
    public static void SaveSelectedAsPrefab()
    {
      GameObject selected = Selection.activeGameObject;
      if (selected == null || !HasDanmakuModule(selected))
      {
        EditorUtility.DisplayDialog("iwa Bili Danmaku", "Select a Bili Danmaku Module object first.", "OK");
        return;
      }

      string path = EditorUtility.SaveFilePanelInProject(
        "Save Bili Danmaku Prefab",
        "Bili Danmaku Module",
        "prefab",
        "Choose where to save the prefab.",
        "Assets/IwaBiliDanmakuV3/Prefabs");

      if (string.IsNullOrEmpty(path)) return;

      EnsureDirectoryForAsset(path);
      GameObject prefab = PrefabUtility.SaveAsPrefabAsset(selected, path);
      if (prefab == null)
      {
        EditorUtility.DisplayDialog("iwa Bili Danmaku", "Failed to save prefab.", "OK");
        return;
      }

      Selection.activeObject = prefab;
      EditorGUIUtility.PingObject(prefab);
    }

    [MenuItem("Tools/PaulKoiPlayer/Advanced/iwaSync3/Create Package Prefab Asset", false, 2002)]
    public static void CreatePrefabAsset()
    {
      string path = DefaultPrefabPath;
      EnsureDirectoryForAsset(path);

      PaulKoiAdapterInstallation.PreparePrograms(typeof(IwaBiliDanmakuModule3), typeof(IwaBiliUrlPrefixHelper3));
      GameObject temp = BuildRig(null, null);
      if (temp == null) return;
      try
      {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
        if (prefab == null)
        {
          EditorUtility.DisplayDialog("iwa Bili Danmaku", "Failed to create prefab asset.", "OK");
          return;
        }

        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
      }
      finally
      {
        UnityEngine.Object.DestroyImmediate(temp);
      }
    }

    private static GameObject BuildRig(VideoCore core, Transform parent)
    {
      GameObject root = new GameObject("Bili Danmaku Module (iwaSync3)", typeof(RectTransform));
      Undo.RegisterCreatedObjectUndo(root, "Create Bili Danmaku Module");
      if (parent != null) root.transform.SetParent(parent, false);
      root.transform.localPosition = new Vector3(CanvasLocalX, CanvasLocalY, CanvasLocalZ);
      root.transform.localRotation = Quaternion.identity;
      root.transform.localScale = Vector3.one;

      Canvas canvas = root.AddComponent<Canvas>();
      canvas.renderMode = RenderMode.WorldSpace;
      canvas.sortingOrder = 20;
      CanvasScaler scaler = root.AddComponent<CanvasScaler>();
      scaler.dynamicPixelsPerUnit = 10f;

      RectTransform canvasRect = root.GetComponent<RectTransform>();
      canvasRect.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
      canvasRect.localScale = Vector3.one * 0.001f;

      GameObject laneObject = new GameObject("Danmaku Lanes", typeof(RectTransform), typeof(RectMask2D));
      laneObject.transform.SetParent(root.transform, false);
      RectTransform laneRoot = laneObject.GetComponent<RectTransform>();
      laneRoot.anchorMin = Vector2.zero;
      laneRoot.anchorMax = Vector2.one;
      laneRoot.offsetMin = Vector2.zero;
      laneRoot.offsetMax = Vector2.zero;

      TextMeshProUGUI[] pool = new TextMeshProUGUI[PoolSize];
      for (int i = 0; i < PoolSize; i++)
      {
        GameObject textObject = new GameObject("Danmaku Text " + i, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(laneObject.transform, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(CanvasWidth, 110f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 52f;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.extraPadding = true;
        text.outlineWidth = DefaultOutlineWidth;
        text.outlineColor = new Color(0f, 0f, 0f, DefaultOutlineAlpha);
        text.gameObject.SetActive(false);
        pool[i] = text;
      }

      GameObject statusObject = new GameObject("Status", typeof(RectTransform), typeof(TextMeshProUGUI));
      statusObject.transform.SetParent(root.transform, false);
      RectTransform statusRect = statusObject.GetComponent<RectTransform>();
      statusRect.anchorMin = new Vector2(0f, 1f);
      statusRect.anchorMax = new Vector2(0f, 1f);
      statusRect.pivot = new Vector2(0f, 1f);
      statusRect.anchoredPosition = new Vector2(16f, -16f);
      statusRect.sizeDelta = new Vector2(700f, 44f);
      TextMeshProUGUI status = statusObject.GetComponent<TextMeshProUGUI>();
      status.raycastTarget = false;
      status.alignment = TextAlignmentOptions.Left;
      status.fontSize = 22f;
      status.color = new Color(1f, 1f, 1f, 0.75f);
      status.text = "idle";
      statusObject.SetActive(false);

      Button displayAreaButton;
      TextMeshProUGUI displayAreaButtonLabel;
      Button danmakuToggleButton;
      TextMeshProUGUI danmakuToggleButtonLabel;
      Button urlPrefixToggleButton;
      TextMeshProUGUI urlPrefixToggleButtonLabel;
      CreateOrFindControlsCanvas(root, out displayAreaButton, out displayAreaButtonLabel, out danmakuToggleButton, out danmakuToggleButtonLabel, out urlPrefixToggleButton, out urlPrefixToggleButtonLabel);

      Component module = root.AddUdonSharpComponent<IwaBiliDanmakuModule3>();

      Component urlPrefixHelper = CreateOrFindUrlPrefixHelper(root, core, urlPrefixToggleButtonLabel);
      WireModule(module, core, laneRoot, status, displayAreaButtonLabel, danmakuToggleButtonLabel, displayAreaButton, danmakuToggleButton, pool);
      WireModuleUrlPrefixControls(module, urlPrefixHelper, urlPrefixToggleButtonLabel, urlPrefixToggleButton);

      return root;
    }

    private static Component CreateOrFindUrlPrefixHelper(GameObject root, VideoCore core, TextMeshProUGUI urlPrefixToggleButtonLabel)
    {
      var helper = root.GetComponentInChildren<IwaBiliUrlPrefixHelper3>(true);
      bool created = helper == null;
      if (created)
      {
        GameObject helperObject = new GameObject("Bili URL Prefix Helper (iwaSync3)");
        Undo.RegisterCreatedObjectUndo(helperObject, "Create Bili URL Prefix Helper");
        helperObject.transform.SetParent(root.transform, false);
        helper = helperObject.AddUdonSharpComponent<IwaBiliUrlPrefixHelper3>();
      }

      WireUrlPrefixHelper(helper, core, urlPrefixToggleButtonLabel);
      if (created) InitializeNewUrlPrefixHelper(helper);
      return helper;
    }

    private static void CreateOrFindControlsCanvas(GameObject root, out Button displayAreaButton, out TextMeshProUGUI displayAreaButtonLabel, out Button danmakuToggleButton, out TextMeshProUGUI danmakuToggleButtonLabel, out Button urlPrefixToggleButton, out TextMeshProUGUI urlPrefixToggleButtonLabel)
    {
      displayAreaButton = null;
      displayAreaButtonLabel = null;
      danmakuToggleButton = null;
      danmakuToggleButtonLabel = null;
      urlPrefixToggleButton = null;
      urlPrefixToggleButtonLabel = null;
      if (root == null) return;

      CleanupLegacyRootButton(root, "Display Area Button");
      CleanupLegacyRootButton(root, "Danmaku Toggle Button");
      CleanupLegacyRootButton(root, "URL Prefix Toggle Button");

      Transform controlsTransform = root.transform.Find(ControlsCanvasName);
      GameObject controlsObject = controlsTransform == null ? null : controlsTransform.gameObject;
      if (controlsObject == null)
      {
        controlsObject = new GameObject(ControlsCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        controlsObject.transform.SetParent(root.transform, false);
      }

      controlsObject.layer = 0;
      RectTransform controlsRect = controlsObject.GetComponent<RectTransform>();
      controlsRect.anchorMin = new Vector2(1f, 1f);
      controlsRect.anchorMax = new Vector2(1f, 1f);
      controlsRect.pivot = new Vector2(0f, 1f);
      controlsRect.anchoredPosition = new Vector2(24f, -18f);
      controlsRect.sizeDelta = new Vector2(ControlsWidth, ControlsHeight);
      Vector3 localPosition = controlsRect.localPosition;
      localPosition.z = ControlsLocalZ;
      controlsRect.localPosition = localPosition;
      controlsRect.localRotation = Quaternion.identity;
      controlsRect.localScale = Vector3.one;

      Canvas canvas = controlsObject.GetComponent<Canvas>();
      if (canvas == null) canvas = controlsObject.AddComponent<Canvas>();
      canvas.renderMode = RenderMode.WorldSpace;
      canvas.overrideSorting = true;
      canvas.sortingOrder = 35;

      CanvasScaler scaler = controlsObject.GetComponent<CanvasScaler>();
      if (scaler == null) scaler = controlsObject.AddComponent<CanvasScaler>();
      scaler.dynamicPixelsPerUnit = 10f;

      GraphicRaycaster raycaster = controlsObject.GetComponent<GraphicRaycaster>();
      if (raycaster == null) raycaster = controlsObject.AddComponent<GraphicRaycaster>();
      raycaster.ignoreReversedGraphics = true;

      EnsureVrcUiShape(controlsObject);
      BoxCollider collider = controlsObject.GetComponent<BoxCollider>();
      if (collider == null) collider = controlsObject.AddComponent<BoxCollider>();
      collider.isTrigger = true;
      collider.center = new Vector3(ControlsWidth * 0.5f, -ControlsHeight * 0.5f, 0f);
      collider.size = new Vector3(ControlsWidth + 24f, ControlsHeight + 24f, 2f);

      CreateOrFindControlsBackground(controlsObject);
      CreateOrFindCycleButton(controlsObject, "Display Area Button", new Vector2(ControlsPadding, -ControlsPadding), "Danmaku: Full", out displayAreaButton, out displayAreaButtonLabel);
      CreateOrFindCycleButton(controlsObject, "Danmaku Toggle Button", new Vector2(ControlsPadding, -(ControlsPadding + ControlButtonHeight + 8f)), "Danmaku: On", out danmakuToggleButton, out danmakuToggleButtonLabel);
      CreateOrFindCycleButton(controlsObject, "URL Prefix Toggle Button", new Vector2(ControlsPadding, -(ControlsPadding + (ControlButtonHeight + 8f) * 2f)), "URL Fill: On", out urlPrefixToggleButton, out urlPrefixToggleButtonLabel);
      SetLayerRecursively(controlsObject, 0);
    }

    private static void CreateOrFindControlsBackground(GameObject controlsObject)
    {
      GameObject backgroundObject = CreateOrFindChild(controlsObject, "BG", typeof(RectTransform), typeof(Image));
      backgroundObject.transform.SetAsFirstSibling();
      RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
      backgroundRect.anchorMin = Vector2.zero;
      backgroundRect.anchorMax = Vector2.one;
      backgroundRect.offsetMin = Vector2.zero;
      backgroundRect.offsetMax = Vector2.zero;
      Image background = backgroundObject.GetComponent<Image>();
      background.color = new Color(0f, 0f, 0f, 0.38f);
      background.raycastTarget = true;
      Material material = GetOrCreateButtonMaterial();
      if (material != null) background.material = material;
    }

    private static void CreateOrFindCycleButton(GameObject controlsObject, string objectName, Vector2 anchoredPosition, string labelText, out Button button, out TextMeshProUGUI label)
    {
      button = null;
      label = null;
      if (controlsObject == null) return;

      Transform buttonTransform = controlsObject.transform.Find(objectName);
      GameObject buttonObject = buttonTransform == null ? null : buttonTransform.gameObject;
      if (buttonObject == null)
      {
        buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(controlsObject.transform, false);
      }

      DestroyComponent<Toggle>(buttonObject);
      Transform oldBackground = buttonObject.transform.Find("Background");
      if (oldBackground != null) UnityEngine.Object.DestroyImmediate(oldBackground.gameObject);

      RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
      buttonRect.anchorMin = new Vector2(0f, 1f);
      buttonRect.anchorMax = new Vector2(0f, 1f);
      buttonRect.pivot = new Vector2(0f, 1f);
      buttonRect.anchoredPosition = anchoredPosition;
      buttonRect.sizeDelta = new Vector2(ControlButtonWidth, ControlButtonHeight);
      buttonRect.localRotation = Quaternion.identity;
      buttonRect.localScale = Vector3.one;

      Image image = buttonObject.GetComponent<Image>();
      if (image == null) image = buttonObject.AddComponent<Image>();
      image.color = new Color(0f, 0f, 0f, 0.62f);
      image.raycastTarget = true;
      Material material = GetOrCreateButtonMaterial();
      if (material != null) image.material = material;

      button = buttonObject.GetComponent<Button>();
      if (button == null) button = buttonObject.AddComponent<Button>();
      button.interactable = true;
      button.targetGraphic = image;
      button.transition = Selectable.Transition.ColorTint;
      ColorBlock colors = button.colors;
      colors.normalColor = Color.white;
      colors.highlightedColor = new Color(0.82f, 0.92f, 1f, 1f);
      colors.pressedColor = new Color(0.58f, 0.78f, 1f, 1f);
      colors.selectedColor = colors.highlightedColor;
      colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
      button.colors = colors;
      Navigation navigation = button.navigation;
      navigation.mode = Navigation.Mode.None;
      button.navigation = navigation;

      Transform labelTransform = buttonObject.transform.Find("Label");
      GameObject labelObject = labelTransform == null ? null : labelTransform.gameObject;
      if (labelObject == null)
      {
        labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(buttonObject.transform, false);
      }

      RectTransform labelRect = labelObject.GetComponent<RectTransform>();
      labelRect.anchorMin = Vector2.zero;
      labelRect.anchorMax = Vector2.one;
      labelRect.offsetMin = Vector2.zero;
      labelRect.offsetMax = Vector2.zero;
      labelRect.localRotation = Quaternion.identity;
      labelRect.localScale = Vector3.one;

      label = labelObject.GetComponent<TextMeshProUGUI>();
      label.raycastTarget = true;
      label.alignment = TextAlignmentOptions.Center;
      label.fontSize = 18f;
      label.fontStyle = FontStyles.Bold;
      label.enableWordWrapping = false;
      label.overflowMode = TextOverflowModes.Ellipsis;
      label.color = new Color(1f, 1f, 1f, 0.94f);
      label.text = labelText;
    }

    private static GameObject CreateOrFindChild(GameObject parent, string objectName, params System.Type[] components)
    {
      Transform child = parent.transform.Find(objectName);
      GameObject childObject = child == null ? null : child.gameObject;
      if (childObject == null)
      {
        childObject = new GameObject(objectName, components);
        childObject.transform.SetParent(parent.transform, false);
      }

      for (int i = 0; i < components.Length; i++)
      {
        if (childObject.GetComponent(components[i]) == null) childObject.AddComponent(components[i]);
      }

      return childObject;
    }

    private static void DestroyComponent<T>(GameObject gameObject) where T : Component
    {
      T component = gameObject == null ? null : gameObject.GetComponent<T>();
      if (component != null) UnityEngine.Object.DestroyImmediate(component);
    }

    private static void CleanupLegacyRootButton(GameObject root, string objectName)
    {
      if (root == null || string.IsNullOrEmpty(objectName)) return;
      Transform legacy = root.transform.Find(objectName);
      if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy.gameObject);
    }

    private static void EnsureVrcUiShape(GameObject canvasObject)
    {
      if (canvasObject == null) return;

      System.Type uiShapeType = FindVrcUiShapeType();
      if (uiShapeType == null)
      {
        Debug.LogWarning("iwa Bili Danmaku: VRC_UiShape type was not found. Add VRC_UiShape to Danmaku Controls Canvas manually if the buttons are not clickable in VRChat.");
        return;
      }

      if (canvasObject.GetComponent(uiShapeType) == null)
      {
        canvasObject.AddComponent(uiShapeType);
      }
    }

    private static System.Type FindVrcUiShapeType()
    {
      System.Type uiShapeType = FindType("VRC.SDK3.Components.VRCUiShape");
      if (uiShapeType == null) uiShapeType = FindType("VRC.SDK3.Components.VRC_UIShape");
      if (uiShapeType == null) uiShapeType = FindType("VRC.SDK3.Components.VRC_UiShape");
      if (uiShapeType == null) uiShapeType = FindType("VRC.SDKBase.VRCUiShape");
      if (uiShapeType == null) uiShapeType = FindType("VRC.SDKBase.VRC_UIShape");
      if (uiShapeType == null) uiShapeType = FindType("VRC.SDKBase.VRC_UiShape");
      if (uiShapeType == null) uiShapeType = FindType("VRCUiShape");
      if (uiShapeType == null) uiShapeType = FindType("VRC_UIShape");
      if (uiShapeType == null) uiShapeType = FindType("VRC_UiShape");
      return uiShapeType;
    }

    private static void SetLayerRecursively(GameObject gameObject, int layer)
    {
      if (gameObject == null) return;
      gameObject.layer = layer;
      for (int i = 0; i < gameObject.transform.childCount; i++)
      {
        SetLayerRecursively(gameObject.transform.GetChild(i).gameObject, layer);
      }
    }

    private static VideoCore FindTargetVideoCore()
    {
      return PaulKoiAdapterInstallation.FindPlayer<VideoCore>(Selection.activeGameObject);
    }

    private static Transform ResolveRigParent(VideoCore core)
    {
      if (core == null) return null;

      Transform playerRoot = FindIwaRoot(core.transform);
      GameObject selected = Selection.activeGameObject;
      if (selected == null) return playerRoot;

      Transform selectedTransform = selected.transform;
      if (playerRoot != null && selectedTransform.IsChildOf(playerRoot)) return playerRoot;
      if (selectedTransform.GetComponentInChildren<VideoCore>(true) != null) return playerRoot;

      return selectedTransform;
    }

    private static Transform FindIwaRoot(Transform coreTransform)
    {
      if (coreTransform == null) return null;

      Transform current = coreTransform;
      while (current.parent != null)
      {
        current = current.parent;
        if (current.GetComponentInChildren<VideoCore>(true) != null)
        {
          return current;
        }
      }

      return coreTransform.parent;
    }


    private static void EnsureDirectoryForAsset(string assetPath)
    {
      string directory = System.IO.Path.GetDirectoryName(assetPath);
      if (string.IsNullOrEmpty(directory)) return;

      string[] parts = directory.Replace("\\", "/").Split('/');
      string current = parts[0];
      for (int i = 1; i < parts.Length; i++)
      {
        string next = current + "/" + parts[i];
        if (!AssetDatabase.IsValidFolder(next))
        {
          AssetDatabase.CreateFolder(current, parts[i]);
        }
        current = next;
      }
    }

    [MenuItem("Tools/PaulKoiPlayer/Advanced/iwaSync3/Wire Selected Bili Danmaku Module", false, 2003)]
    public static void WireSelectedModule()
    {
      if (!PaulKoiAdapterInstallation.CanInstall(Selection.activeGameObject)) return;
      GameObject selected = Selection.activeGameObject;
      if (selected == null)
      {
        EditorUtility.DisplayDialog("iwa Bili Danmaku", "Select the Bili Danmaku Module object first.", "OK");
        return;
      }

      Component module = selected.GetComponent("IwaBiliDanmakuModule3");
      if (module == null)
      {
        EditorUtility.DisplayDialog("iwa Bili Danmaku", "Selected object does not have IwaBiliDanmakuModule3. Add it in Inspector first.", "OK");
        return;
      }

      PaulKoiAdapterInstallation.PreparePrograms(typeof(IwaBiliDanmakuModule3), typeof(IwaBiliUrlPrefixHelper3));
      VideoCore core = FindTargetVideoCore();
      RectTransform laneRoot = selected.transform.Find("Danmaku Lanes") as RectTransform;
      TextMeshProUGUI status = null;
      Transform statusTransform = selected.transform.Find("Status");
      if (statusTransform != null) status = statusTransform.GetComponent<TextMeshProUGUI>();
      Button displayAreaButton;
      TextMeshProUGUI displayAreaButtonLabel;
      Button danmakuToggleButton;
      TextMeshProUGUI danmakuToggleButtonLabel;
      Button urlPrefixToggleButton;
      TextMeshProUGUI urlPrefixToggleButtonLabel;
      RemoveRootGraphicRaycaster(selected);
      CreateOrFindControlsCanvas(selected, out displayAreaButton, out displayAreaButtonLabel, out danmakuToggleButton, out danmakuToggleButtonLabel, out urlPrefixToggleButton, out urlPrefixToggleButtonLabel);
      TextMeshProUGUI[] pool = selected.GetComponentsInChildren<TextMeshProUGUI>(true);
      WireModule(module, core, laneRoot, status, displayAreaButtonLabel, danmakuToggleButtonLabel, displayAreaButton, danmakuToggleButton, pool);
      Component urlPrefixHelper = CreateOrFindUrlPrefixHelper(selected, core, urlPrefixToggleButtonLabel);
      WireModuleUrlPrefixControls(module, urlPrefixHelper, urlPrefixToggleButtonLabel, urlPrefixToggleButton);
      ApplyVisualStyleFromModule(module, pool);
      EditorUtility.DisplayDialog("iwa Bili Danmaku", "References wired.", "OK");
    }

    [MenuItem("Tools/PaulKoiPlayer/Advanced/iwaSync3/Apply Selected Bili Danmaku Visual Style", false, 2005)]
    public static void ApplySelectedVisualStyle()
    {
      GameObject selected = Selection.activeGameObject;
      if (selected == null)
      {
        EditorUtility.DisplayDialog("iwa Bili Danmaku", "Select the Bili Danmaku Module object first.", "OK");
        return;
      }

      Component module = selected.GetComponent("IwaBiliDanmakuModule3");
      if (module == null)
      {
        EditorUtility.DisplayDialog("iwa Bili Danmaku", "Selected object does not have IwaBiliDanmakuModule3.", "OK");
        return;
      }

      ApplyVisualStyleFromModule(module, selected.GetComponentsInChildren<TextMeshProUGUI>(true));
      EditorUtility.DisplayDialog("iwa Bili Danmaku", "Visual style applied.", "OK");
    }

    [MenuItem("Tools/PaulKoiPlayer/Advanced/iwaSync3/Wire Selected Bili URL Prefix Helper", false, 2004)]
    public static void WireSelectedUrlPrefixHelper()
    {
      GameObject selected = Selection.activeGameObject;
      if (selected == null)
      {
        EditorUtility.DisplayDialog("iwa Bili Danmaku", "Select the Bili URL Prefix Helper object first.", "OK");
        return;
      }

      Component helper = selected.GetComponent("IwaBiliUrlPrefixHelper3");
      if (helper == null)
      {
        EditorUtility.DisplayDialog("iwa Bili Danmaku", "Selected object does not have IwaBiliUrlPrefixHelper3.", "OK");
        return;
      }

      Button urlPrefixToggleButton = null;
      TextMeshProUGUI urlPrefixToggleButtonLabel = null;
      Transform moduleRoot = selected.transform.parent;
      if (moduleRoot != null)
      {
        Button displayAreaButton;
        TextMeshProUGUI displayAreaButtonLabel;
        Button danmakuToggleButton;
        TextMeshProUGUI danmakuToggleButtonLabel;
        CreateOrFindControlsCanvas(moduleRoot.gameObject, out displayAreaButton, out displayAreaButtonLabel, out danmakuToggleButton, out danmakuToggleButtonLabel, out urlPrefixToggleButton, out urlPrefixToggleButtonLabel);
      }

      WireUrlPrefixHelper(helper, FindTargetVideoCore(), urlPrefixToggleButtonLabel);
      EditorUtility.DisplayDialog("iwa Bili Danmaku", "URL prefix helper references wired.", "OK");
    }

    private static void InitializeNewUrlPrefixHelper(IwaBiliUrlPrefixHelper3 helper)
    {
      helper.SetProgramVariable("_urlPrefix", new VRCUrl(DefaultUrlPrefix));
      helper.SetProgramVariable("_enableUrlPrefixOnInput", true);
      helper.SetProgramVariable("_keepPrefixWhenEmpty", false);
      helper.SetProgramVariable("_refreshSeconds", 3f);
      helper.SetProgramVariable("_inputWatchSeconds", 0.25f);
      EditorUtility.SetDirty(helper);
    }

    private static void WireUrlPrefixHelper(Component helper, VideoCore core, TextMeshProUGUI urlPrefixToggleButtonLabel)
    {
      if (helper == null) return;

      VRCUrlInputField addressInput = FindIwaSyncAddressInput(core);

      SerializedObject serialized = new SerializedObject(helper);
      SerializedProperty addressProperty = serialized.FindProperty("_addressUrlInputField");
      if (addressProperty?.objectReferenceValue is VRCUrlInputField existingInput) addressInput = existingInput;
      else if (addressProperty != null && addressInput != null) addressProperty.objectReferenceValue = addressInput;

      SerializedProperty labelProperty = serialized.FindProperty("_urlPrefixToggleButtonLabel");
      if (labelProperty != null) labelProperty.objectReferenceValue = urlPrefixToggleButtonLabel;

      serialized.ApplyModifiedPropertiesWithoutUndo();

      AddPrefixInputEventTriggers(addressInput, helper, "ApplyPrefixToEmptyField");
    }

    private static void AddPrefixInputEventTriggers(VRCUrlInputField inputField, Component helper, string eventName)
    {
      if (inputField == null || helper == null) return;

      UdonSharpBehaviour behaviour = helper as UdonSharpBehaviour;
      if (behaviour == null)
      {
        Debug.LogWarning("iwa Bili Danmaku: URL prefix helper is not an UdonSharpBehaviour, cannot wire input click events.");
        return;
      }

      EventTrigger trigger = inputField.GetComponent<EventTrigger>();
      if (trigger == null) trigger = Undo.AddComponent<EventTrigger>(inputField.gameObject);
      Undo.RecordObject(trigger, "Wire PaulKoiPlayer URL input");
      if (trigger.triggers == null) trigger.triggers = new System.Collections.Generic.List<EventTrigger.Entry>();

      AddPrefixInputEventTrigger(trigger, EventTriggerType.Select, behaviour, eventName);
      AddPrefixInputEventTrigger(trigger, EventTriggerType.PointerClick, behaviour, eventName);
      PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);
    }

    private static void AddPrefixInputEventTrigger(EventTrigger trigger, EventTriggerType eventType, UdonSharpBehaviour behaviour, string eventName)
    {
      for (int i = 0; i < trigger.triggers.Count; i++)
      {
        EventTrigger.Entry existingEntry = trigger.triggers[i];
        if (existingEntry == null || existingEntry.eventID != eventType) continue;

        int persistentCount = existingEntry.callback.GetPersistentEventCount();
        for (int p = 0; p < persistentCount; p++)
        {
          if (existingEntry.callback.GetPersistentTarget(p) == behaviour &&
              existingEntry.callback.GetPersistentMethodName(p) == nameof(UdonSharpBehaviour.SendCustomEvent))
          {
            return;
          }
        }
      }

      EventTrigger.Entry entry = new EventTrigger.Entry { eventID = eventType };
      UnityEventTools.AddStringPersistentListener(entry.callback, behaviour.SendCustomEvent, eventName);
      trigger.triggers.Add(entry);
    }

    private static VRCUrlInputField FindIwaSyncAddressInput(VideoCore core)
    {
      if (core == null) return null;

      VRCUrlInputField input = PaulKoiAdapterInstallation.FindBoundUrlInput<HoshinoLabs.IwaSync3.Udon.IwaSync3>(core, "_addressInput");
      if (input != null) return input;

      Transform root = FindIwaRoot(core.transform);
      if (root == null) root = core.transform;

      input = FindInputAtPath(root, "Canvas (1)/Panel/Address");
      if (input != null) return input;

      input = FindInputAtPath(root, "Canvas (1)/Address");
      if (input != null) return input;

      VRCUrlInputField[] inputs = root.GetComponentsInChildren<VRCUrlInputField>(true);
      for (int i = 0; i < inputs.Length; i++)
      {
        if (inputs[i] != null && inputs[i].name == "Address") return inputs[i];
      }

      return inputs.Length > 0 ? inputs[0] : null;
    }

    private static VRCUrlInputField FindInputAtPath(Transform root, string path)
    {
      if (root == null || string.IsNullOrEmpty(path)) return null;

      Transform target = root.Find(path);
      return target == null ? null : target.GetComponent<VRCUrlInputField>();
    }

    private static void WireModule(Component module, VideoCore core, RectTransform laneRoot, TextMeshProUGUI status, TextMeshProUGUI displayAreaButtonLabel, TextMeshProUGUI danmakuToggleButtonLabel, Button displayAreaButton, Button danmakuToggleButton, TextMeshProUGUI[] rawPool)
    {
      if (module == null) return;

      SerializedObject serialized = new SerializedObject(module);
      SerializedProperty coreProperty = serialized.FindProperty("_core");
      if (coreProperty != null && core != null) coreProperty.objectReferenceValue = core;

      SerializedProperty laneProperty = serialized.FindProperty("_laneRoot");
      if (laneProperty != null) laneProperty.objectReferenceValue = laneRoot;

      SerializedProperty statusProperty = serialized.FindProperty("_statusText");
      if (statusProperty != null) statusProperty.objectReferenceValue = status;

      SerializedProperty displayAreaLabelProperty = serialized.FindProperty("_displayAreaButtonLabel");
      if (displayAreaLabelProperty != null) displayAreaLabelProperty.objectReferenceValue = displayAreaButtonLabel;

      SerializedProperty danmakuToggleLabelProperty = serialized.FindProperty("_danmakuToggleButtonLabel");
      if (danmakuToggleLabelProperty != null) danmakuToggleLabelProperty.objectReferenceValue = danmakuToggleButtonLabel;

      SetBool(serialized, "_loadFromCurrentIwaSyncUrl", true);
      SetInt(serialized, "_laneCount", 12);
      SetFloat(serialized, "_lineHeight", 92f);
      SetFloat(serialized, "_scrollDuration", 8f);
      SetFloat(serialized, "_staticDuration", 4f);
      SetBool(serialized, "_dropDanmakuWhenLanesAreFull", true);
      SetFloat(serialized, "_laneSpawnSlackSeconds", 0.05f);
      SetFloat(serialized, "_statusVisibleSeconds", 2f);
      SetFloat(serialized, "_baseFontSize", 52f);
      SetFloat(serialized, "_fontScale", 1.1f);
      SetFloat(serialized, "_lineSpacing", 1.35f);
      SetFloat(serialized, "_characterWidth", 48f);
      SetFloat(serialized, "_textAlpha", 0.72f);
      SetInt(serialized, "_displayAreaMode", 0);
      SetBool(serialized, "_editorBoldText", true);
      SetBool(serialized, "_editorHeavyOutlineEnabled", true);
      SetFloat(serialized, "_editorOutlineWidth", DefaultOutlineWidth);
      SetFloat(serialized, "_editorOutlineAlpha", DefaultOutlineAlpha);
      SetInt(serialized, "_maxDanmakuLines", 4096);

      SerializedProperty poolProperty = serialized.FindProperty("_textPool");
      if (poolProperty != null)
      {
        int count = 0;
        for (int i = 0; i < rawPool.Length; i++)
        {
          if (rawPool[i] != null && rawPool[i].name.StartsWith("Danmaku Text")) count++;
        }

        poolProperty.arraySize = count;
        int cursor = 0;
        for (int i = 0; i < rawPool.Length; i++)
        {
          if (rawPool[i] == null || !rawPool[i].name.StartsWith("Danmaku Text")) continue;
          poolProperty.GetArrayElementAtIndex(cursor).objectReferenceValue = rawPool[i];
          cursor++;
        }
      }

      serialized.ApplyModifiedPropertiesWithoutUndo();
      AddModuleButtonClick(displayAreaButton, module, "CycleDisplayAreaMode");
      AddModuleButtonClick(danmakuToggleButton, module, "ToggleDanmaku");
      ApplyVisualStyleFromModule(module, rawPool);
    }

    private static void WireModuleUrlPrefixControls(Component module, Component urlPrefixHelper, TextMeshProUGUI urlPrefixToggleButtonLabel, Button urlPrefixToggleButton)
    {
      if (module == null) return;

      SerializedObject serialized = new SerializedObject(module);

      SerializedProperty helperProperty = serialized.FindProperty("_urlPrefixHelper");
      if (helperProperty != null) helperProperty.objectReferenceValue = urlPrefixHelper;

      SerializedProperty labelProperty = serialized.FindProperty("_urlPrefixToggleButtonLabel");
      if (labelProperty != null) labelProperty.objectReferenceValue = urlPrefixToggleButtonLabel;

      SetBool(serialized, "_urlPrefixFillEnabled", true);

      serialized.ApplyModifiedPropertiesWithoutUndo();
      AddModuleButtonClick(urlPrefixToggleButton, module, "ToggleUrlPrefixBackfill");
    }

    private static void AddModuleButtonClick(Button button, Component module, string eventName)
    {
      if (button == null || module == null || string.IsNullOrEmpty(eventName)) return;

      UnityAction<string> sendEvent;
      if (!TryGetSendCustomEventAction(module, out sendEvent))
      {
        Debug.LogWarning("iwa Bili Danmaku: module is not an UdonSharpBehaviour, cannot wire controls button.");
        return;
      }

      button.onClick = new Button.ButtonClickedEvent();
      UnityEventTools.AddStringPersistentListener(button.onClick, sendEvent, eventName);
      EditorUtility.SetDirty(button);
    }

    private static void RemoveRootGraphicRaycaster(GameObject root)
    {
      if (root == null) return;

      GraphicRaycaster raycaster = root.GetComponent<GraphicRaycaster>();
      if (raycaster == null) return;

      Undo.DestroyObjectImmediate(raycaster);
      EditorUtility.SetDirty(root);
    }

    private static bool TryGetSendCustomEventAction(Component component, out UnityAction<string> sendEvent)
    {
      sendEvent = null;

      UdonSharpBehaviour behaviour = component as UdonSharpBehaviour;
      if (behaviour == null) return false;

      try
      {
        UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(behaviour);
        if (backing != null)
        {
          sendEvent = backing.SendCustomEvent;
          return true;
        }
      }
      catch (System.Exception exception)
      {
        Debug.LogWarning("iwa Bili Danmaku: failed to resolve backing UdonBehaviour, falling back to UdonSharp proxy. " + exception.Message);
      }

      sendEvent = behaviour.SendCustomEvent;
      return true;
    }

    private static void ApplyVisualStyleFromModule(Component module, TextMeshProUGUI[] rawPool)
    {
      if (module == null || rawPool == null) return;

      SerializedObject serialized = new SerializedObject(module);
      bool boldText = GetBool(serialized, "_editorBoldText", true);
      bool heavyOutlineEnabled = GetBool(serialized, "_editorHeavyOutlineEnabled", true);
      float outlineWidth = GetFloat(serialized, "_editorOutlineWidth", DefaultOutlineWidth);
      float outlineAlpha = GetFloat(serialized, "_editorOutlineAlpha", DefaultOutlineAlpha);
      float baseFontSize = GetFloat(serialized, "_baseFontSize", 52f);
      ApplyVisualStyle(rawPool, boldText, heavyOutlineEnabled, outlineWidth, outlineAlpha, baseFontSize);
    }

    private static void ApplyVisualStyle(TextMeshProUGUI[] rawPool, bool boldText, bool heavyOutlineEnabled, float outlineWidth, float outlineAlpha, float baseFontSize)
    {
      float width = heavyOutlineEnabled ? Mathf.Clamp(outlineWidth, 0f, 0.5f) : 0f;
      Color outlineColor = new Color(0f, 0f, 0f, heavyOutlineEnabled ? Mathf.Clamp01(outlineAlpha) : 0f);
      Material outlineMaterial = GetOrCreateOutlineMaterial(rawPool, width, outlineColor);

      for (int i = 0; i < rawPool.Length; i++)
      {
        TextMeshProUGUI text = rawPool[i];
        if (text == null || !text.name.StartsWith("Danmaku Text")) continue;

        Undo.RecordObject(text, "Apply Bili Danmaku Visual Style");
        text.fontSize = Mathf.Clamp(baseFontSize, 12f, 120f);
        text.fontStyle = boldText ? FontStyles.Bold : FontStyles.Normal;
        text.extraPadding = true;
        text.outlineWidth = width;
        text.outlineColor = outlineColor;
        if (outlineMaterial != null)
        {
          text.fontSharedMaterial = outlineMaterial;
          text.fontMaterial = outlineMaterial;
        }
        text.UpdateMeshPadding();
        EditorUtility.SetDirty(text);
      }
    }

    private static Material GetOrCreateOutlineMaterial(TextMeshProUGUI[] rawPool, float outlineWidth, Color outlineColor)
    {
      Material material = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
      if (material == null)
      {
        Material source = FindSourceFontMaterial(rawPool);
        if (source == null)
        {
          Debug.LogWarning("iwa Bili Danmaku: could not find a TMP source material for outline. Component outline values were still applied.");
          return null;
        }

        EnsureDirectoryForAsset(OutlineMaterialPath);
        material = new Material(source);
        material.name = "Bili Danmaku TMP Outline";
        AssetDatabase.CreateAsset(material, OutlineMaterialPath);
      }

      ApplyTmpOutlineMaterial(material, outlineWidth, outlineColor);
      EditorUtility.SetDirty(material);
      AssetDatabase.SaveAssets();
      return material;
    }

    private static Material GetOrCreateButtonMaterial()
    {
      Material material = AssetDatabase.LoadAssetAtPath<Material>(ButtonMaterialPath);
      Shader shader = Shader.Find("VRChat/Mobile/Worlds/Supersampled UI");
      if (shader == null) shader = Shader.Find(ButtonShaderName);
      if (shader == null)
      {
        Debug.LogWarning("iwa Bili Danmaku: UI button shader was not found. Button images may trigger the VRChat SDK built-in UI shader alert.");
        return material;
      }

      if (material == null)
      {
        EnsureDirectoryForAsset(ButtonMaterialPath);
        material = new Material(shader);
        material.name = "Bili Danmaku UI Button";
        AssetDatabase.CreateAsset(material, ButtonMaterialPath);
      }

      if (material.shader != shader) material.shader = shader;
      if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
      EditorUtility.SetDirty(material);
      AssetDatabase.SaveAssets();
      return material;
    }

    private static Material FindSourceFontMaterial(TextMeshProUGUI[] rawPool)
    {
      if (rawPool == null) return null;

      for (int i = 0; i < rawPool.Length; i++)
      {
        TextMeshProUGUI text = rawPool[i];
        if (text == null || !text.name.StartsWith("Danmaku Text")) continue;

        Material material = text.fontSharedMaterial;
        if (material != null && AssetDatabase.GetAssetPath(material) != OutlineMaterialPath) return material;

        material = text.fontMaterial;
        if (material != null && AssetDatabase.GetAssetPath(material) != OutlineMaterialPath) return material;
      }

      return null;
    }

    private static void ApplyTmpOutlineMaterial(Material material, float outlineWidth, Color outlineColor)
    {
      if (material == null) return;

      ApplyMirrorReadableShader(material);
      material.EnableKeyword("OUTLINE_ON");
      material.EnableKeyword("UNDERLAY_ON");
      if (material.HasProperty("_OutlineWidth")) material.SetFloat("_OutlineWidth", outlineWidth);
      if (material.HasProperty("_OutlineColor")) material.SetColor("_OutlineColor", outlineColor);
      if (material.HasProperty("_OutlineSoftness")) material.SetFloat("_OutlineSoftness", 0f);
      if (material.HasProperty("_FaceDilate")) material.SetFloat("_FaceDilate", DefaultFaceDilate);
      if (material.HasProperty("_WeightNormal")) material.SetFloat("_WeightNormal", DefaultWeightNormal);
      if (material.HasProperty("_WeightBold")) material.SetFloat("_WeightBold", DefaultWeightBold);
      if (material.HasProperty("_ScaleRatioA")) material.SetFloat("_ScaleRatioA", 1f);
      if (material.HasProperty("_UnderlayColor")) material.SetColor("_UnderlayColor", outlineColor);
      if (material.HasProperty("_UnderlayOffsetX")) material.SetFloat("_UnderlayOffsetX", 0f);
      if (material.HasProperty("_UnderlayOffsetY")) material.SetFloat("_UnderlayOffsetY", 0f);
      if (material.HasProperty("_UnderlayDilate")) material.SetFloat("_UnderlayDilate", DefaultUnderlayDilate);
      if (material.HasProperty("_UnderlaySoftness")) material.SetFloat("_UnderlaySoftness", DefaultUnderlaySoftness);
      if (material.HasProperty("_MirrorFlip")) material.SetInt("_MirrorFlip", 1);
      if (material.HasProperty("_IWBDMForceMirrorFlip")) material.SetFloat("_IWBDMForceMirrorFlip", 0f);
    }

    private static void ApplyMirrorReadableShader(Material material)
    {
      Shader shader = Shader.Find(MirrorReadableShaderName);
      if (shader == null)
      {
        Debug.LogWarning("iwa Bili Danmaku: mirror-readable TMP shader was not found. Keeping the current TMP shader.");
        return;
      }

      if (material.shader != shader)
      {
        material.shader = shader;
      }
    }

    private static void SetInt(SerializedObject serialized, string name, int value)
    {
      SerializedProperty property = serialized.FindProperty(name);
      if (property != null) property.intValue = value;
    }

    private static void SetFloat(SerializedObject serialized, string name, float value)
    {
      SerializedProperty property = serialized.FindProperty(name);
      if (property != null) property.floatValue = value;
    }

    private static void SetBool(SerializedObject serialized, string name, bool value)
    {
      SerializedProperty property = serialized.FindProperty(name);
      if (property != null) property.boolValue = value;
    }

    private static float GetFloat(SerializedObject serialized, string name, float fallback)
    {
      SerializedProperty property = serialized.FindProperty(name);
      return property != null ? property.floatValue : fallback;
    }

    private static bool GetBool(SerializedObject serialized, string name, bool fallback)
    {
      SerializedProperty property = serialized.FindProperty(name);
      return property != null ? property.boolValue : fallback;
    }

    private static bool HasDanmakuModule(GameObject gameObject)
    {
      if (gameObject == null) return false;
      System.Type moduleType = FindType("IwaBiliDanmakuV3.IwaBiliDanmakuModule3");
      if (moduleType != null) return gameObject.GetComponent(moduleType) != null;
      return gameObject.GetComponent("IwaBiliDanmakuModule3") != null;
    }

    private static System.Type FindType(string fullName)
    {
      System.Reflection.Assembly[] assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
      for (int i = 0; i < assemblies.Length; i++)
      {
        System.Type type = assemblies[i].GetType(fullName);
        if (type != null) return type;
      }
      return null;
    }
  }

}

