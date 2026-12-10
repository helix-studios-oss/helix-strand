#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Strand.Json;
using Strand.Runtime;
using Strand.Unity;
using Strand.Values;
using UnityEngine;

namespace Strand.Modules.Save
{
    /// <summary>
    /// Save State: marks an object whose state goes into save files. Choose what to keep: its Local
    /// Variables, its position, rotation and scale, and whether it is active. The id links the object to its
    /// entry in the file, so keep it unique and stable.
    /// </summary>
    [AddComponentMenu("Strand/Save State")]
    [Icon(StrandIconPaths.Folder + "strand-save-state.png")]
    public sealed class StrandSaveState : MonoBehaviour
    {
        [SerializeField] string id = "";
        [SerializeField] bool localVariables = true;
        [SerializeField] bool transformState = false;
        [SerializeField] bool activeState = false;

        public string Id => id;
        public bool LocalVariables => localVariables;
        public bool TransformState => transformState;
        public bool ActiveState => activeState;

        void Reset() => id = NewId();

        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 12);

        /// <summary>Gives the component a fresh id, for example after duplicating its object.</summary>
        public void RegenerateId() => id = NewId();
    }
}
