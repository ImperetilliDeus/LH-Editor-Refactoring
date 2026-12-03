using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    // A part as it was when cached (a copied blade: as its source was when copied).
    private sealed class PartState
    {
        public readonly Transform Transform;
        public readonly Quaternion LocalRotation;
        public readonly ParametricPartSource Source;

        public PartState(Transform transform)
        {
            Transform = transform;
            LocalRotation = transform.localRotation;
            MeshFilter meshFilter = transform.GetComponent<MeshFilter>();
            bool hasMesh = meshFilter != null && meshFilter.sharedMesh != null;
            Source = new ParametricPartSource
            {
                Name = transform.name,
                LocalPosition = transform.localPosition,
                LocalScale = transform.localScale,
                Active = transform.gameObject.activeSelf,
                HasMesh = hasMesh,
                MeshSize = hasMesh ? meshFilter.sharedMesh.bounds.size : Vector3.zero,
            };
        }
    }
}
