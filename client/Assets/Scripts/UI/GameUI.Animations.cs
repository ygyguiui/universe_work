using UnityEngine;

namespace Starforge
{
    // The post-boot score sheet was intentionally removed. Boot now returns directly to the live first-person desktop.
    public partial class GameUI
    {
        private void UpdateModalAnimations()
        {
            UpdateShopAnimation();
            UpdateModalAnimationsAssistant();
        }
    }
}
