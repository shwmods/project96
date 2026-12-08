using UnityEngine;

namespace Project96.Track
{
    /// <summary>
    /// Individual trigger gate placed around the oval. Notifies its owning
    /// <see cref="TrackCheckpointSystem"/> whenever a vehicle collider passes through.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class TrackCheckpoint : MonoBehaviour
    {
        [SerializeField] private int checkpointIndex;
        [SerializeField] private bool isStartFinish;
        [SerializeField] private TrackCheckpointSystem owner;

        public int CheckpointIndex => checkpointIndex;
        public bool IsStartFinish => isStartFinish;

        public void Configure(TrackCheckpointSystem system, int index, bool startFinish)
        {
            owner = system;
            checkpointIndex = index;
            isStartFinish = startFinish;

            BoxCollider box = GetComponent<BoxCollider>();
            box.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (owner == null || other == null)
            {
                return;
            }

            // Identify the vehicle by its attached Rigidbody (if present), otherwise root transform.
            GameObject racer = other.attachedRigidbody != null
                ? other.attachedRigidbody.gameObject
                : other.transform.root.gameObject;

            owner.NotifyCheckpointEntered(this, racer);
        }
    }
}
