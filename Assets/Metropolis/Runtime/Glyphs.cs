using UnityEngine;
using UnityEngine.UIElements;

namespace Metropolis.Foundation
{
    // Line segments in a 32 x 24 view box, batched into the panel draw list.
    internal static class Glyphs
    {
        public static readonly int[] Mark = { 2,22,2,3, 2,3,16,17, 16,17,30,3, 30,3,30,22, 9,16,16,22, 16,22,23,16 };
        public static readonly int[] Pause = { 13,5,13,19, 19,5,19,19 };

        public static void Draw(MeshGenerationContext ctx, int[] lines)
        {
            var element = ctx.visualElement;
            var size = element.contentRect;
            var origin = size.center - new Vector2(16,12);
            Color32 tint = lines == Mark ? new Color32(138,202,228,255) : (Color32)element.resolvedStyle.color;
            var data = ctx.Allocate(lines.Length, lines.Length/4*6);
            void Point(Vector2 v) => data.SetNextVertex(new Vertex {
                position = new Vector3(v.x,v.y,Vertex.nearZ), tint = tint
            });
            for (int i = 0; i < lines.Length; i += 4)
            {
                Vector2 a = origin + new Vector2(lines[i],lines[i+1]);
                Vector2 b = origin + new Vector2(lines[i+2],lines[i+3]);
                Vector2 normal = Vector2.Perpendicular((b-a).normalized)*1.5f;
                Point(a-normal); Point(b-normal); Point(b+normal); Point(a+normal);
                data.SetNextIndex((ushort)i); data.SetNextIndex((ushort)(i+1)); data.SetNextIndex((ushort)(i+2));
                data.SetNextIndex((ushort)i); data.SetNextIndex((ushort)(i+2)); data.SetNextIndex((ushort)(i+3));
            }
        }
    }
}
