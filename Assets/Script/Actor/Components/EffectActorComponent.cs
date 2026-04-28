using UnityEngine;

namespace GameFramework
{
    public class EffectActorComponent : ActorComponentBase
    {
        public override ActorComponentType GetActorComponentType() => ActorComponentType.Effect;

        private GameObject _ropeLineObject = null;
        private LineRenderer _ropeLineRenderer = null;

        private static Material s_lineMaterial = null;

        public override void OnRelease()
        {
            DestroyRopeLine();
        }

        public void CreateRopeLine()
        {
            if (_ropeLineObject != null)
                return;

            if (_ownerActor == null || _ownerActor._transform == null)
                return;

            _ropeLineObject = new GameObject("TempEffect_RopeLine");
            _ropeLineObject.transform.SetParent(_ownerActor._transform, worldPositionStays: true);

            _ropeLineRenderer = _ropeLineObject.AddComponent<LineRenderer>();
            _ropeLineRenderer.positionCount = 2;
            _ropeLineRenderer.useWorldSpace = true;
            _ropeLineRenderer.startWidth = 0.03f;
            _ropeLineRenderer.endWidth = 0.03f;

            EnsureLineMaterial();
            if (s_lineMaterial != null)
                _ropeLineRenderer.sharedMaterial = s_lineMaterial;
        }

        public void DestroyRopeLine()
        {
            _ropeLineRenderer = null;

            if (_ropeLineObject == null)
                return;

            Object.Destroy(_ropeLineObject);
            _ropeLineObject = null;
        }

        public void UpdateRopeLine(Vector3 startWorld, Vector3 endWorld)
        {
            if (_ropeLineRenderer == null)
                return;

            _ropeLineRenderer.SetPosition(0, startWorld);
            _ropeLineRenderer.SetPosition(1, endWorld);
        }

        private static void EnsureLineMaterial()
        {
            if (s_lineMaterial != null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader == null)
                return;

            s_lineMaterial = new Material(shader);
        }
    }
}
