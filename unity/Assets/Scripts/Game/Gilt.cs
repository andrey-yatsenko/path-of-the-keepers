using UnityEngine;
using UnityEngine.UI;

namespace Keepers.Game
{
    /// <summary>Отлив металла на однострочной надписи: верх букв светлее, низ темнее и теплее. Цвет самой надписи остаётся её цветом.</summary>
    public sealed class Gilt : BaseMeshEffect
    {
        static readonly Color Low = new Color(0.93f, 0.62f, 0.36f);
        const float Light = 0.45f; // насколько верх белее

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;
            var v = new UIVertex(); float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < mesh.currentVertCount; i++) { mesh.PopulateUIVertex(ref v, i); min = Mathf.Min(min, v.position.y); max = Mathf.Max(max, v.position.y); }
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref v, i); Color c = v.color; float k = Mathf.InverseLerp(min, max, v.position.y), a = c.a;
                c = Color.Lerp(c * Low, Color.Lerp(c, Color.white, Light), k); c.a = a; v.color = c; mesh.SetUIVertex(v, i);
            }
        }
    }
}
