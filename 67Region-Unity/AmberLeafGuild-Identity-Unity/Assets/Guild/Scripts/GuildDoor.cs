using UnityEngine;

namespace AmberLeaf
{
    public sealed class GuildDoor : MonoBehaviour
    {
        [SerializeField] private Transform leftLeaf;
        [SerializeField] private Transform rightLeaf;
        private float opening;
        private bool posed;

        public void Configure(Transform left, Transform right)
        {
            leftLeaf = left;
            rightLeaf = right;
        }

        public bool Pose(bool open, float deltaTime)
        {
            float next = Mathf.MoveTowards(opening, open ? 1 : 0, deltaTime * 2.7f);
            if (posed && opening == next) return false;
            bool movedAtLatch = posed && ((opening == 0 && next > 0) || (opening > 0 && next == 0));
            opening = next;
            posed = true;
            float angle = Mathf.SmoothStep(0, 74f, opening);
            leftLeaf.localRotation = Quaternion.Euler(0, -angle, 0);
            rightLeaf.localRotation = Quaternion.Euler(0, angle, 0);
            return movedAtLatch;
        }
    }
}
