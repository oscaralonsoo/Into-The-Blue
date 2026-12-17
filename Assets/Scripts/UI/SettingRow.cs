using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>Una fila del menu: nombre del ajuste, valor y dos botones para cambiarlo.</summary>
    public class SettingRow : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private TMP_Text value;
        [SerializeField] private Button previous;
        [SerializeField] private Button next;

        private Func<string> read;
        private Func<bool> isVisible;

        /// <summary>'change' recibe -1 o +1. 'isVisible' oculta la fila cuando el ajuste no se usa.</summary>
        public void Setup(string title, Func<string> read, Action<int> change, Func<bool> isVisible = null)
        {
            this.read = read;
            this.isVisible = isVisible;
            name = title;
            label.text = title;
            previous.onClick.AddListener(() => change(-1));
            next.onClick.AddListener(() => change(1));
        }

        public void Refresh()
        {
            gameObject.SetActive(isVisible == null || isVisible());
            value.text = read();
        }
    }
}
