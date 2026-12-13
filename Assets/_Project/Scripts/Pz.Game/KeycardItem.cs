// 权限卡拾取物：M1 用方块占位，美术替换后不再改逻辑
// @trace ART-003
using UnityEngine;

namespace Pz.Game
{
    public sealed class KeycardItem : MonoBehaviour, IInteractable
    {
        public int level = 1;

        private void Update()
        {
            transform.Rotate(0f, 45f * Time.deltaTime, 0f, Space.World);
        }

        public string GetPrompt(PlayerInteractor player)
        {
            return "[E] 拾取权限卡 L" + level;
        }

        public void Interact(PlayerInteractor player)
        {
            player.GrantCard(level);
            Destroy(gameObject);
        }
    }
}
