using System;
using System.Collections.Generic;
using Kingdoms.Core;
using Kingdoms.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kingdoms.UI
{
    /// <summary>Small helpers to build the interface from code.</summary>
    internal static class Ui
    {
        public static VisualElement Box(string classes, params VisualElement[] children)
        {
            var element = new VisualElement();
            Style(element, classes);
            foreach (VisualElement child in children)
            {
                if (child != null) element.Add(child);
            }
            return element;
        }

        public static Label Text(string text, string classes = "text")
        {
            var label = new Label(text);
            Style(label, classes);
            return label;
        }

        public static Button Button(string text, Action action, string classes = "", bool enabled = true)
        {
            var button = new Button(() =>
            {
                AudioDirector.Play(Sound.Click);
                action();
            }) { text = text };
            button.ClearClassList();
            button.AddToClassList("button");
            Style(button, classes);
            button.SetEnabled(enabled);
            return button;
        }

        public static VisualElement Icon(string id, string classes)
        {
            var image = new Image { image = GameSession.Instance.Library.Icon(id), scaleMode = ScaleMode.ScaleToFit };
            Style(image, classes);
            return image;
        }

        public static VisualElement Bar(float value, Color? color = null)
        {
            var fill = new VisualElement();
            fill.AddToClassList("bar-fill");
            fill.style.width = Length.Percent(Mathf.Clamp01(value) * 100);
            if (color.HasValue) fill.style.backgroundColor = color.Value;
            return Box("bar", fill);
        }

        /// <summary>Price list; missing goods are shown in red.</summary>
        public static VisualElement Cost(IEnumerable<ResourceAmount> cost, int gold = 0)
        {
            VisualElement row = Box("row");
            KingdomState kingdom = GameSession.Instance.Kingdom;
            foreach (ResourceAmount item in cost)
            {
                row.Add(Box("cost", Icon("SM_RES_" + item.Type, "cost-icon"), Text(item.Amount.ToString(), kingdom.Stored(item.Type) < item.Amount ? "bad" : "")));
            }
            if (gold > 0) row.Add(Box("cost", Icon("SM_RES_Gold", "cost-icon"), Text(gold.ToString(), kingdom.Gold < gold ? "bad" : "")));
            return row;
        }

        private static void Style(VisualElement element, string classes)
        {
            foreach (string name in classes.Split(' '))
            {
                if (name.Length > 0) element.AddToClassList(name);
            }
        }
    }
}
