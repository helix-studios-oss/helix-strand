#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// Adds shots that are not Strand Shot Cameras, such as the Character module's Strand Follow Camera. Register one
    /// with <see cref="UnityCameraWorld.AddSource"/>.
    /// </summary>
    public interface IStrandShotSource
    {
        /// <summary>Adds the GameObjects that are shots now.</summary>
        void Collect(List<GameObject> shots);

        /// <summary>The settings a GameObject's shot starts with, or null when it is not one of this source's.</summary>
        ShotSettings? Describe(GameObject obj);

        /// <summary>Called every frame before the brain places the camera, to copy values the component changed.</summary>
        void Sync(GameObject obj, CameraService service);
    }
}
