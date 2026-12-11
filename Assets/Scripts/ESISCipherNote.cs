using System.Globalization;
using System.Text;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(ESISPickup))]
public sealed class ESISCipherNote : MonoBehaviour
{
    [SerializeField, TextArea] private string solution = "LABORATORIO 04";
    [SerializeField, TextArea] private string hint = "Usa la clave de símbolos. Los puntos distinguen los grupos.";
    [SerializeField] private bool showKey = true;
    [SerializeField] private ESISTimerSettings timer = new ESISTimerSettings();
    public string Solution => Normalize(solution);
    public string Hint => hint;
    public bool ShowKey => showKey;
    public ESISTimerSettings Timer => timer;
    public static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var sb = new StringBuilder(); bool space = false;
        foreach (char c in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            char upper = char.ToUpperInvariant(c);
            if ((upper >= 'A' && upper <= 'Z') || (upper >= '0' && upper <= '9'))
            { if (space && sb.Length > 0) sb.Append(' '); sb.Append(upper); space = false; }
            else space = true;
        }
        return sb.ToString();
    }
}

// Pigpen: A-I grid, J-R dotted grid, S-V X, W-Z dotted X. Digits remain literal.
// Drawn from code, no external font or package required.
public static class ESISPigpen
{
    private static Texture2D[] glyphs;
    private static void Line(Texture2D tex, int x0, int y0, int x1, int y1)
    {
        int steps = Mathf.Max(Mathf.Abs(x1-x0), Mathf.Abs(y1-y0));
        for (int i=0; i<=steps; i++)
        {
            float t = steps == 0 ? 0f : (float)i/steps;
            int x=Mathf.RoundToInt(Mathf.Lerp(x0,x1,t)), y=Mathf.RoundToInt(Mathf.Lerp(y0,y1,t));
            for(int dy=-1;dy<=1;dy++) for(int dx=-1;dx<=1;dx++)
                if(x+dx>=0 && x+dx<32 && y+dy>=0 && y+dy<32) tex.SetPixel(x+dx,31-(y+dy),Color.white);
        }
    }
    private static void Ensure()
    {
        if(glyphs!=null && glyphs[0]!=null) return;
        glyphs=new Texture2D[26];
        for(int i=0;i<26;i++)
        {
            var t=new Texture2D(32,32,TextureFormat.RGBA32,false) { filterMode=FilterMode.Bilinear, wrapMode=TextureWrapMode.Clamp, hideFlags=HideFlags.HideAndDontSave };
            t.SetPixels32(new Color32[32*32]);
            if(i<18)
            {
                int n=i%9, row=n/3, col=n%3;
                if(row>0) Line(t,5,5,27,5);
                if(row<2) Line(t,5,27,27,27);
                if(col>0) Line(t,5,5,5,27);
                if(col<2) Line(t,27,5,27,27);
            }
            else
            {
                switch((i-18)%4)
                {
                    case 0: Line(t,5,5,16,16); Line(t,27,5,16,16); break;
                    case 1: Line(t,5,5,16,16); Line(t,5,27,16,16); break;
                    case 2: Line(t,5,27,16,16); Line(t,27,27,16,16); break;
                    case 3: Line(t,27,5,16,16); Line(t,27,27,16,16); break;
                }
            }
            if((i>=9 && i<18) || i>=22)
            {
                int x=16,y=16;
                if(i>=22) { switch((i-18)%4) { case 0:y=7;break;case 1:x=7;break;case 2:y=25;break;case 3:x=25;break; } }
                for(int dy=-2;dy<=2;dy++) for(int dx=-2;dx<=2;dx++) if(dx*dx+dy*dy<=5) t.SetPixel(x+dx,31-(y+dy),Color.white);
            }
            t.Apply(false,true); glyphs[i]=t;
        }
    }
    public static void DrawGlyph(Rect rect, char c, Color ink, GUIStyle digits)
    {
        if(c>='A' && c<='Z') { Ensure(); Color old=GUI.color; GUI.color=ink; GUI.DrawTexture(rect,glyphs[c-'A'],ScaleMode.ScaleToFit,true); GUI.color=old; }
        else if(c!=' ') GUI.Label(rect,c.ToString(),digits);
    }
}
