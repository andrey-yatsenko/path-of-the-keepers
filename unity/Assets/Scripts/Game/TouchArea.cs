using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Кнопка меньше пальца ловит нажатия и вокруг себя: Apple просит не меньше 44 × 44 pt. На вид ничего не меняется.</summary>
    [RequireComponent(typeof(Image))]
    public sealed class TouchArea : UIBehaviour
    {
        const float Finger = 118; // 44 pt при ширине холста 1080 на экране в 402 pt

        protected override void OnEnable() => Fit();
        protected override void OnRectTransformDimensionsChange() => Fit();

        void Fit()
        {
            var size = ((RectTransform)transform).rect.size; float x = Mathf.Min(0, (size.x - Finger) / 2), y = Mathf.Min(0, (size.y - Finger) / 2);
            GetComponent<Image>().raycastPadding = new Vector4(x, y, x, y);
        }
    }
}
