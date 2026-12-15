using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UnicornRogue
{
    /// <summary>
    /// 키보드로 조작하는 화면 · 창 하나 (메인 화면, 편성 창, 회복소 …). 빌드 스크립트가 붙인다.
    /// 켜진 범위 중 가장 나중에 켜진 것이 지금 조작하는 범위다 (창이 열리면 그 창, 닫히면 뒤 화면).
    /// 방향키 커서는 이 범위 밖으로 나가지 않고, Esc · Backspace는 onCancel을 부른다.
    /// </summary>
    public class KeyboardScope : MonoBehaviour
    {
        [Tooltip("열렸을 때 커서가 처음 놓일 칸 (못 쓰면 범위 안의 첫 버튼)")]
        public Selectable firstSelected;
        [Tooltip("Esc · Backspace (뒤로 · 닫기)")]
        public UnityEvent onCancel = new UnityEvent();

        /// <summary>이 범위에서 마지막으로 커서가 있던 곳 (창이 닫혀 돌아오면 그 자리로).</summary>
        public GameObject LastSelected { get; set; }

        private static readonly List<KeyboardScope> open = new List<KeyboardScope>();

        /// <summary>지금 조작하는 범위 (없으면 null).</summary>
        public static KeyboardScope Top => open.Count > 0 ? open[open.Count - 1] : null;

        private void OnEnable()
        {
            open.Remove(this);
            open.Add(this);
            LastSelected = null; // 새로 열릴 때는 첫 칸부터
        }

        private void OnDisable() => open.Remove(this);

        /// <summary>이 범위 안의 칸인가 (켜져 있어야 함).</summary>
        public bool Contains(GameObject go) =>
            go != null && go.activeInHierarchy && go.transform.IsChildOf(transform);

        /// <summary>커서를 처음 놓을 곳: firstSelected, 못 쓰면 범위 안의 첫 버튼.</summary>
        public GameObject FirstValid()
        {
            if (firstSelected != null && firstSelected.IsActive() && firstSelected.IsInteractable()) return firstSelected.gameObject;
            foreach (var s in GetComponentsInChildren<Selectable>())
                if (s.IsActive() && s.IsInteractable() && s.navigation.mode != Navigation.Mode.None) return s.gameObject;
            return null;
        }
    }
}
