using UnityEngine;
using UnityEngine.UIElements;

// Local paths on a 24-unit canvas keep the icons sharp at both menu scales.
internal static class R07Glyphs
{
    private static readonly Color[] Tints =
    {
        new(.32f, .92f, .82f), new(.38f, .78f, 1f), new(1f, .76f, .37f), new(.82f, .64f, 1f)
    };
    internal static void Bind(VisualElement element, System.Func<int> symbol)
    {
        element.generateVisualContent += context => Draw(context, symbol());
    }

    private static readonly int[] TalentShapes =
    {
        0,1,2,20,21,22,23,24, 3,4,5,25,26,27,28,29,
        6,7,8,30,31,32,33,34, 9,10,11,35,36,37,38,39, 40,41,42,43
    };

    internal static void BindTalent(VisualElement element, System.Func<int> selection)
    {
        element.generateVisualContent += ctx =>
        {
            int id = selection();
            Draw(ctx, TalentShapes[id], SkillWebView.Colors[id / 8]);
        };
    }

    private static void Draw(MeshGenerationContext ctx, int id, Color? color = null)
    {
        var p = ctx.painter2D;
        var rect = ctx.visualElement.contentRect;
        float unit = Mathf.Min(rect.width, rect.height) / 24;
        if (unit <= 0) return;
        p.lineWidth = 1.8f * unit;
        p.lineCap = LineCap.Round;
        p.lineJoin = LineJoin.Round;
        p.strokeColor = color ?? Tints[id < 12 ? id / 3 : (id - 12) % 4];
        Vector2 At(float x, float y) => rect.center + unit * new Vector2(x - 12, y - 12);
        void Path(params int[] xy)
        {
            p.BeginPath();
            p.MoveTo(At(xy[0], xy[1]));
            for (int i = 2; i < xy.Length; i += 2) p.LineTo(At(xy[i], xy[i+1]));
            p.Stroke();
        }
        void Ring(int x, int y, int r)
        {
            p.BeginPath();
            p.Arc(At(x, y), r * unit, Angle.Degrees(0), Angle.Degrees(360));
            p.Stroke();
        }
        switch (id)
        {
            case 0:
                Path(12,21,2,11,2,7,5,4,9,4,12,7,15,4,19,4,22,7,22,11,12,21);
                break;
            case 1:
                Ring(12,12,7); Ring(12,12,2);
                Path(12,1,12,5); Path(12,19,12,23); Path(1,12,5,12); Path(19,12,23,12);
                break;
            case 2: Path(14,2,4,14,11,14,9,22,20,9,13,9,14,2); break;
            case 3: case 15:
                Path(12,2,21,6,20,15,12,22,4,15,3,6,12,2);
                Path(8,11,11,14,16,9);
                break;
            case 4: Path(9,3,15,3,15,9,21,9,21,15,15,15,15,21,9,21,9,15,3,15,3,9,9,9,9,3); break;
            case 5: Path(3,10,5,5,12,2,19,5,22,12,19,19,12,22,6,19); Path(2,4,3,10,9,9); Path(12,7,12,12,16,14); break;
            case 6: case 14: Path(4,4,12,12,4,20); Path(12,4,20,12,12,20); break;
            case 7: Path(3,9,12,3,21,9,12,15,3,9); Path(3,15,12,21,21,15); break;
            case 8: Path(5,14,15,4,21,3,20,9,10,19,5,14); Path(3,21,6,18); Path(3,10,8,5); break;
            case 9: Path(1,12,6,12,9,3,14,21,17,12,23,12); break;
            case 10: case 19:
                Path(12,2,12,22); Path(3,7,21,17); Path(3,17,21,7); Path(9,4,12,7,15,4); Path(9,20,12,17,15,20);
                break;
            case 11: Ring(12,12,4); Ring(12,12,9); Path(12,1,12,5); Path(12,19,12,23); break;
            case 12: case 13:
                Path(2,4,9,6,15,6,22,4,20,12,17,12,17,20,7,20,7,12,4,12,2,4);
                if (id == 13) { Path(9,11,15,11); Path(9,15,15,15); }
                break;
            case 20: Path(1,6,9,10,12,3,15,10,23,6,17,15,12,19,7,15,1,6); Path(12,13,12,22); break;
            case 21: Path(12,1,14,9,22,12,14,15,12,23,10,15,2,12,10,9,12,1); break;
            case 22: Path(2,5,8,12,2,19); Path(22,5,16,12,22,19); Ring(12,12,2); break;
            case 23: Path(5,3,12,10,19,3); Path(5,10,12,17,19,10); Path(6,21,18,21); break;
            case 24: Ring(12,12,10); Ring(8,8,1); Ring(16,16,1); Ring(8,16,1); Ring(16,8,1); Ring(12,12,1); break;
            case 25: Path(4,4,20,4,20,20,4,20,4,4); Path(1,8,7,8,17,16,23,16); break;
            case 26: Path(2,7,20,7,20,17,2,17,2,7); Path(23,10,23,14); Path(6,12,12,12); Path(9,9,9,15); break;
            case 27: Path(3,5,12,2,21,5,21,13,12,22,3,13,3,5); Path(3,8,12,13,21,8); Path(12,13,12,21); break;
            case 28: Path(2,16,3,10,7,5,17,5,21,10,22,16,2,16); Path(8,20,16,20); Ring(12,11,2); break;
            case 29: Path(8,4,16,4,21,10,19,17,12,22,5,17,3,10,8,4); Path(12,7,12,13); Ring(12,17,1); break;
            case 30: Ring(12,12,6); Ring(12,12,2); Path(3,12,3,7,8,3,16,3,21,7); Path(21,3,21,7,17,7); Path(3,17,8,21,16,21,21,17,21,12); break;
            case 31: Ring(12,8,6); Path(5,15,2,18,10,18); Path(15,18,20,18); Path(9,22,14,22); break;
            case 32: Ring(12,12,10); Ring(12,12,5); Path(12,12,19,5); Ring(6,15,1); break;
            case 33: Path(2,18,8,18,15,6,22,6); Path(18,2,22,6,18,10); Path(2,6,6,6,8,9); Path(15,15,17,18,22,18); break;
            case 34: Path(1,7,15,7,20,10,15,13,1,13); Path(4,4,10,4); Path(6,17,18,17); Path(13,20,22,20); break;
            case 35: Path(13,2,14,9,19,6,21,14,17,21,7,21,3,14,5,9,8,12,13,2); Path(10,18,12,13,15,18); break;
            case 36: Ring(16,8,5); Path(2,19,11,10); Path(6,22,15,13); Path(2,12,7,7); break;
            case 37: Path(2,12,8,2,16,2,22,12,16,22,8,22,2,12); Path(13,6,9,13,14,13,11,18); break;
            case 38: Path(12,2,19,11,19,16,15,21,9,21,5,16,5,11,12,2); Path(9,14,15,14); Path(12,11,12,17); break;
            case 39: Ring(12,12,5); Path(12,1,12,4); Path(12,20,12,23); Path(1,12,4,12); Path(20,12,23,12); Path(5,5,6,6); Path(18,18,19,19); Path(5,19,6,18); Path(18,6,19,5); break;
            case 40: Path(12,2,20,12,19,17,15,21,9,21,5,17,4,12,12,2); Path(1,13,8,13,11,9,14,16,17,13,23,13); break;
            case 41: Path(12,2,21,6,20,15,12,22,4,15,3,6,12,2); Path(13,6,9,12,14,12,11,17); break;
            case 42: Ring(8,12,6); Ring(16,12,6); Path(9,3,15,3); Path(9,21,15,21); break;
            case 43: Ring(12,12,9); Path(12,3,12,9); Path(12,15,12,21); Path(3,12,9,12); Path(15,12,21,12); Ring(12,12,1); break;
            case 16: Ring(12,12,9); Ring(12,12,5); break;
            case 17: Ring(6,12,5); Ring(18,12,5); break;
            case 18: Ring(12,12,10); Ring(12,7,2); Ring(8,15,2); Ring(16,15,2); break;
        }
    }
}
