// Built only outside Unity, so code in Assets/Scripts/Core compiles without the engine. Every member must
// compute exactly what UnityEngine.Bounds computes (see Unity's published C# reference source).
namespace UnityEngine
{
    public struct Bounds
    {
        private Vector3 m_Center;
        private Vector3 m_Extents;

        public Bounds(Vector3 center, Vector3 size)
        {
            m_Center = center;
            m_Extents = size * 0.5F;
        }

        public Vector3 center
        {
            get => m_Center;
            set => m_Center = value;
        }

        public Vector3 size
        {
            get => m_Extents * 2.0F;
            set => m_Extents = value * 0.5F;
        }

        public Vector3 extents
        {
            get => m_Extents;
            set => m_Extents = value;
        }

        public Vector3 min => center - extents;

        public Vector3 max => center + extents;
    }
}
