using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using VRC.SDK3.Components;
using VRC.Udon;

namespace PaulKoiPlayer.AdapterEditor
{
  internal static class PaulKoiPrefixInputEvents
  {
    internal static void Wire(VRCUrlInputField input, UdonSharpBehaviour helper, string eventName, bool repairOnly = false)
    {
      if (input == null || helper == null) return;
      UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(helper);
      if (backing == null) return;

      EventTrigger trigger = input.GetComponent<EventTrigger>();
      if (trigger == null)
      {
        // Do not add a new event interceptor to an existing field just because the world is being built.
        if (repairOnly) return;
        trigger = Undo.AddComponent<EventTrigger>(input.gameObject);
      }
      if (!repairOnly) Undo.RecordObject(trigger, "Wire PaulKoiPlayer URL input");

      Bind(trigger, EventTriggerType.Select, helper, backing, eventName);
      Bind(trigger, EventTriggerType.PointerEnter, helper, backing, eventName);
      Bind(trigger, EventTriggerType.PointerClick, helper, backing, eventName);
      if (!repairOnly)
      {
        PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);
        EditorUtility.SetDirty(trigger);
      }
    }

    private static void Bind(EventTrigger trigger, EventTriggerType eventType, UdonSharpBehaviour helper,
      UdonBehaviour backing, string eventName)
    {
      var entries = trigger.triggers;
      using var serialized = new SerializedObject(trigger);
      SerializedProperty listeners = serialized.FindProperty("m_Delegates");
      if (listeners == null || listeners.arraySize != entries.Count) return;

      // Match the event argument too: other controls can send different events to the same Udon component.
      bool wired = false;
      for (int i = entries.Count - 1; i >= 0; i--)
      {
        var existing = entries[i];
        if (existing == null || existing.eventID != eventType) continue;
        var calls = listeners.GetArrayElementAtIndex(i).FindPropertyRelative("callback.m_PersistentCalls.m_Calls");
        for (int p = existing.callback.GetPersistentEventCount() - 1; p >= 0; p--)
        {
          var target = existing.callback.GetPersistentTarget(p);
          if ((target != helper && target != backing) || existing.callback.GetPersistentMethodName(p) != nameof(UdonBehaviour.SendCustomEvent)) continue;
          var call = calls != null && p < calls.arraySize ? calls.GetArrayElementAtIndex(p) : null;
          if (call?.FindPropertyRelative("m_Mode")?.intValue != (int)PersistentListenerMode.String ||
              call.FindPropertyRelative("m_Arguments.m_StringArgument")?.stringValue != eventName) continue;
          if (wired) UnityEventTools.RemovePersistentListener(existing.callback, p);
          else if (target == helper) UnityEventTools.RegisterStringPersistentListener(existing.callback, p, backing.SendCustomEvent, eventName);
          wired = true;
        }
      }
      if (wired) return;

      var entry = new EventTrigger.Entry { eventID = eventType };
      UnityEventTools.AddStringPersistentListener(entry.callback, backing.SendCustomEvent, eventName);
      entries.Add(entry);
    }
  }
}
