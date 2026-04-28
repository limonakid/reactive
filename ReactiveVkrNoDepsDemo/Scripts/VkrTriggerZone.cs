using UnityEngine;

namespace ReactiveVkrNoDepsDemo
{
    public enum TriggerKind
    {
        Bonus,
        Damage
    }

    [RequireComponent(typeof(Collider))]
    public sealed class VkrTriggerZone : MonoBehaviour
    {
        public TriggerKind Kind = TriggerKind.Bonus;
        public int Value = 10;
        public bool DisableAfterTrigger = true;

        private void Reset()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            var controller = other.GetComponent<VkrDemoController>();
            if (controller == null) return;

            controller.HandleWorldTrigger(this);

            if (DisableAfterTrigger && Kind == TriggerKind.Bonus)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
