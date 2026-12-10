#nullable enable
namespace Strand.Unity.Editing
{
    /// <summary>The Event documents of the demo scene. Also used by the tests to check they stay valid.</summary>
    public static class StrandDemoDocuments
    {
        static string J(string singleQuoted) => singleQuoted.Replace('\'', '"');

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Welcome = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-welcome',
  'name': 'Welcome',
  'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
  'instructions': [
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Welcome to Strand!  K: pick up the key   Space: open the door   F5: save   F9: load', 'seconds': 7 } },
    { 'type': 'core.debug.log@1', 'params': { 'text': 'Strand demo started' } }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Save = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-save',
  'name': 'Save with F5',
  'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/f5' } } ],
  'instructions': [
    { 'type': 'save.game.save@1' },
    { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#0' }, 'channel': 'ui' } },
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Game saved. Press F9 to load it.', 'seconds': 2 } }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Load = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-load',
  'name': 'Load with F9',
  'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/f9' } } ],
  'instructions': [
    { 'type': 'save.game.load@1' },
    {
      'type': 'core.control.else@1',
      'params': {
        'then': [
          { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'No save yet. Press F5 first.', 'seconds': 2 } },
          { 'type': 'core.control.stop@1' }
        ]
      }
    },
    { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#0' }, 'channel': 'ui', 'pitch': 0.8 } },
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Game loaded.', 'seconds': 2 } }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Spin = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-spin',
  'name': 'Spin',
  'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
  'instructions': [
    {
      'type': 'core.control.while@1',
      'note': 'No Conditions means always: spin forever.',
      'params': {
        'body': [
          { 'type': 'tween.transform.rotate-by@1', 'params': { 'angles': [0, 360, 0], 'duration': 2, 'ease': 'linear', 'space': 'world' } }
        ]
      }
    }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string Float = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-float',
  'name': 'Float',
  'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
  'instructions': [
    {
      'type': 'core.control.while@1',
      'params': {
        'body': [
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, 0.25, 0], 'duration': 1, 'ease': 'in-out-sine' } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, -0.25, 0], 'duration': 1, 'ease': 'in-out-sine' } }
        ]
      }
    }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string PickUp = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-pick-up',
  'name': 'Pick up the key',
  'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/k' } } ],
  'instructions': [
    { 'type': 'core.variables.set@1', 'params': { 'name': 'hasKey', 'value': true } },
    { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#0' } } },
    { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'You picked up the key! Now press Space.', 'seconds': 3 } },
    { 'type': 'tween.transform.scale-to@1', 'params': { 'scale': [0, 0, 0], 'duration': 0.35, 'ease': 'in-back' } },
    { 'type': 'unity.gameobject.set-active@1', 'params': { 'active': false } }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string LampColor = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-lamp',
  'name': 'Lamp shows the key',
  'triggers': [
    { 'type': 'core.lifecycle.on-start@1' },
    { 'type': 'core.variables.on-change@1', 'params': { 'scope': 'global', 'name': 'hasKey' } }
  ],
  'instructions': [
    {
      'type': 'core.control.if@1',
      'params': {
        'conditions': [
          { 'type': 'core.logic.is-true@1', 'params': { 'value': { 'signal': 'core.variables.get@1', 'params': { 'name': 'hasKey' } } } }
        ],
        'then': [
          { 'type': 'tween.renderer.color-to@1', 'params': { 'color': '#3BD16F', 'duration': 0.4 } }
        ]
      }
    },
    {
      'type': 'core.control.else@1',
      'params': {
        'then': [
          { 'type': 'tween.renderer.color-to@1', 'params': { 'color': '#E5383B', 'duration': 0.4 } }
        ]
      }
    }
  ]
}
");

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string OpenDoor = J(@"{
  'format': 'strand.event/0',
  'id': 'demo-open-door',
  'name': 'Open the door',
  'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/space' } } ],
  'instructions': [
    {
      'type': 'core.control.if@1',
      'params': {
        'conditions': [
          { 'type': 'core.logic.is-true@1', 'params': { 'value': { 'signal': 'core.variables.get@1', 'params': { 'name': 'hasKey' } } } }
        ],
        'then': [
          { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#0' } } },
          { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'The door opens!', 'seconds': 2 } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, 2.6, 0], 'duration': 1.2, 'ease': 'out-cubic' } },
          { 'type': 'core.control.wait-seconds@1', 'params': { 'seconds': 2 } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, -2.6, 0], 'duration': 1, 'ease': 'out-bounce' } }
        ]
      }
    },
    {
      'type': 'core.control.else@1',
      'params': {
        'then': [
          { 'type': 'audio.sound.play@1', 'params': { 'clip': { 'asset': '#1' } } },
          { 'type': 'unity.ui.show-message@1', 'params': { 'text': 'Locked. Press K to pick up the key first.', 'seconds': 2.5 } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0.12, 0, 0], 'duration': 0.05, 'ease': 'linear' } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [-0.24, 0, 0], 'duration': 0.1, 'ease': 'linear' } },
          { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0.12, 0, 0], 'duration': 0.05, 'ease': 'linear' } }
        ]
      }
    }
  ]
}
");
    }
}
