using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IntoTheBlue
{
    /// <summary>Una pregunta del menu con todas sus respuestas a la vista: se elige con un solo clic.</summary>
    public class OptionRow : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [Tooltip("Boton que se copia para cada respuesta.")]
        [SerializeField] private Button template;
        [SerializeField] private Color normalColor = Color.gray;
        [SerializeField] private Color selectedColor = Color.white;
        [SerializeField] private Color normalText = Color.white;
        [SerializeField] private Color selectedText = Color.black;

        private readonly List<Button> buttons = new List<Button>();
        private string title;
        private Func<int> selected;
        private Func<bool> isVisible;

        /// <summary>'selected' devuelve la respuesta marcada, o -1 si ninguna coincide.</summary>
        public void Setup(string title, string[] options, Func<int> selected, Action<int> choose,
            Func<bool> isVisible = null)
        {
            this.title = title;
            this.selected = selected;
            this.isVisible = isVisible;

            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                Button button = Instantiate(template, template.transform.parent);
                button.GetComponentInChildren<TMP_Text>().text = options[i];
                button.onClick.AddListener(() => choose(index));
                button.gameObject.SetActive(true);
                buttons.Add(button);
            }
            template.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            gameObject.SetActive(isVisible == null || isVisible());

            int current = selected();
            // Ninguna marcada: el valor se ha afinado en "Mes opcions".
            label.text = current < 0 ? $"{title}\n<size=65%>A mida</size>" : title;
            for (int i = 0; i < buttons.Count; i++)
            {
                ColorBlock colors = buttons[i].colors;
                colors.normalColor = colors.selectedColor = i == current ? selectedColor : normalColor;
                colors.highlightedColor = i == current ? selectedColor : Color.Lerp(normalColor, selectedColor, 0.3f);
                buttons[i].colors = colors;
                buttons[i].GetComponentInChildren<TMP_Text>().color = i == current ? selectedText : normalText;
            }
        }
    }
}
