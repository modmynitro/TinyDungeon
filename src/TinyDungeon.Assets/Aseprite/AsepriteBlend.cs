namespace TinyDungeon.Assets.Aseprite;

/// <summary>
/// Pixel blending as Aseprite does it, using its 8-bit integer math so imported frames match its PNG exports.
/// </summary>
/// <remarks>
/// <para>
/// Every mode works the same way: compute a blended color from backdrop and source with the mode's
/// formula, keep the source alpha, then composite that onto the backdrop with source-over
/// (<see cref="Normal"/>) at the given opacity.
/// </para>
/// <para>
/// Over fully transparent backdrop pixels, every mode acts like <see cref="AsepriteBlendMode.Normal"/>.
/// Over partly transparent backdrops, non-normal modes may differ slightly from Aseprite's
/// "new blending" option.
/// </para>
/// </remarks>
internal static class AsepriteBlend
{
    /// <summary>Blends one source pixel into <paramref name="dst"/> (4 bytes, RGBA) in place.</summary>
    /// <param name="dst">Backdrop pixel; receives the result.</param>
    /// <param name="sr">Source red.</param>
    /// <param name="sg">Source green.</param>
    /// <param name="sb">Source blue.</param>
    /// <param name="sa">Source alpha.</param>
    /// <param name="opacity">Extra opacity (layer × cel), 0..255.</param>
    /// <param name="mode">Blend mode.</param>
    public static void Blend(Span<byte> dst, int sr, int sg, int sb, int sa, int opacity, AsepriteBlendMode mode)
    {
        if (mode != AsepriteBlendMode.Normal && dst[3] != 0 && sa != 0)
        {
            int br = dst[0], bg = dst[1], bb = dst[2];
            switch (mode)
            {
                case AsepriteBlendMode.Hue:
                case AsepriteBlendMode.Saturation:
                case AsepriteBlendMode.Color:
                case AsepriteBlendMode.Luminosity:
                    BlendNonSeparable(mode, br, bg, bb, ref sr, ref sg, ref sb);
                    break;
                default:
                    sr = Separable(mode, br, sr);
                    sg = Separable(mode, bg, sg);
                    sb = Separable(mode, bb, sb);
                    break;
            }
        }

        Normal(dst, sr, sg, sb, sa, opacity);
    }

    /// <summary>Source-over compositing (Aseprite's <c>rgba_blender_normal</c>).</summary>
    private static void Normal(Span<byte> dst, int sr, int sg, int sb, int sa, int opacity)
    {
        if (dst[3] == 0)
        {
            dst[0] = (byte)sr;
            dst[1] = (byte)sg;
            dst[2] = (byte)sb;
            dst[3] = (byte)Mul(sa, opacity);
            return;
        }
        if (sa == 0)
        {
            return;
        }

        int ba = dst[3];
        sa = Mul(sa, opacity);
        var ra = sa + ba - Mul(ba, sa);
        dst[0] = (byte)(dst[0] + (sr - dst[0]) * sa / ra);
        dst[1] = (byte)(dst[1] + (sg - dst[1]) * sa / ra);
        dst[2] = (byte)(dst[2] + (sb - dst[2]) * sa / ra);
        dst[3] = (byte)ra;
    }

    /// <summary>Per-channel blend functions, on 0..255 values.</summary>
    private static int Separable(AsepriteBlendMode mode, int b, int s) => mode switch
    {
        AsepriteBlendMode.Multiply => Mul(b, s),
        AsepriteBlendMode.Screen => Screen(b, s),
        AsepriteBlendMode.Overlay => HardLight(s, b),
        AsepriteBlendMode.Darken => Math.Min(b, s),
        AsepriteBlendMode.Lighten => Math.Max(b, s),
        AsepriteBlendMode.ColorDodge => ColorDodge(b, s),
        AsepriteBlendMode.ColorBurn => ColorBurn(b, s),
        AsepriteBlendMode.HardLight => HardLight(b, s),
        AsepriteBlendMode.SoftLight => SoftLight(b, s),
        AsepriteBlendMode.Difference => Math.Abs(b - s),
        AsepriteBlendMode.Exclusion => b + s - 2 * Mul(b, s),
        AsepriteBlendMode.Addition => Math.Min(b + s, 255),
        AsepriteBlendMode.Subtract => Math.Max(b - s, 0),
        AsepriteBlendMode.Divide => Divide(b, s),
        _ => s,
    };

    /// <summary><c>a·b/255</c>, rounded (Aseprite's <c>MUL_UN8</c>).</summary>
    private static int Mul(int a, int b)
    {
        var t = a * b + 0x80;
        return ((t >> 8) + t) >> 8;
    }

    /// <summary><c>a·255/b</c>, rounded (Aseprite's <c>DIV_UN8</c>).</summary>
    private static int Div(int a, int b) => (a * 0xFF + b / 2) / b;

    private static int Screen(int b, int s) => b + s - Mul(b, s);

    private static int HardLight(int b, int s) => s < 128 ? Mul(b, s << 1) : Screen(b, (s << 1) - 255);

    private static int ColorDodge(int b, int s)
    {
        if (b == 0)
        {
            return 0;
        }
        s = 255 - s;
        return b >= s ? 255 : Div(b, s);
    }

    private static int ColorBurn(int b, int s)
    {
        if (b == 255)
        {
            return 255;
        }
        b = 255 - b;
        return b >= s ? 0 : 255 - Div(b, s);
    }

    private static int SoftLight(int bi, int si)
    {
        double b = bi / 255.0, s = si / 255.0, r;
        if (s <= 0.5)
        {
            r = b - (1.0 - 2.0 * s) * b * (1.0 - b);
        }
        else
        {
            var d = b <= 0.25 ? ((16.0 * b - 12.0) * b + 4.0) * b : Math.Sqrt(b);
            r = b + (2.0 * s - 1.0) * (d - b);
        }
        return (int)(r * 255 + 0.5);
    }

    private static int Divide(int b, int s)
    {
        if (b == 0)
        {
            return 0;
        }
        return b >= s ? 255 : Div(b, s);
    }

    // --- Non-separable modes (W3C compositing spec formulas, as used by Aseprite) ---

    private static void BlendNonSeparable(AsepriteBlendMode mode, int br, int bg, int bb, ref int sr, ref int sg, ref int sb)
    {
        double r0 = br / 255.0, g0 = bg / 255.0, b0 = bb / 255.0;
        double r1 = sr / 255.0, g1 = sg / 255.0, b1 = sb / 255.0;
        double r, g, b;

        switch (mode)
        {
            case AsepriteBlendMode.Hue:
                (r, g, b) = (r1, g1, b1);
                SetSaturation(ref r, ref g, ref b, Saturation(r0, g0, b0));
                SetLuminosity(ref r, ref g, ref b, Luminosity(r0, g0, b0));
                break;
            case AsepriteBlendMode.Saturation:
                (r, g, b) = (r0, g0, b0);
                SetSaturation(ref r, ref g, ref b, Saturation(r1, g1, b1));
                SetLuminosity(ref r, ref g, ref b, Luminosity(r0, g0, b0));
                break;
            case AsepriteBlendMode.Color:
                (r, g, b) = (r1, g1, b1);
                SetLuminosity(ref r, ref g, ref b, Luminosity(r0, g0, b0));
                break;
            default: // Luminosity
                (r, g, b) = (r0, g0, b0);
                SetLuminosity(ref r, ref g, ref b, Luminosity(r1, g1, b1));
                break;
        }

        sr = (int)(255.0 * r);
        sg = (int)(255.0 * g);
        sb = (int)(255.0 * b);
    }

    private static double Luminosity(double r, double g, double b) => 0.3 * r + 0.59 * g + 0.11 * b;

    private static double Saturation(double r, double g, double b) => Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));

    private static void SetLuminosity(ref double r, ref double g, ref double b, double l)
    {
        var d = l - Luminosity(r, g, b);
        r += d;
        g += d;
        b += d;

        // Clip back into gamut while keeping the luminosity.
        l = Luminosity(r, g, b);
        var n = Math.Min(r, Math.Min(g, b));
        var x = Math.Max(r, Math.Max(g, b));
        if (n < 0)
        {
            r = l + (r - l) * l / (l - n);
            g = l + (g - l) * l / (l - n);
            b = l + (b - l) * l / (l - n);
        }
        if (x > 1)
        {
            r = l + (r - l) * (1 - l) / (x - l);
            g = l + (g - l) * (1 - l) / (x - l);
            b = l + (b - l) * (1 - l) / (x - l);
        }
    }

    private static void SetSaturation(ref double r, ref double g, ref double b, double s)
    {
        // Operate on the channels sorted by value: min, mid, max.
        ref var min = ref r;
        ref var mid = ref g;
        ref var max = ref b;
        if (min > mid) { ref var t = ref min; min = ref mid; mid = ref t; }
        if (mid > max) { ref var t = ref mid; mid = ref max; max = ref t; }
        if (min > mid) { ref var t = ref min; min = ref mid; mid = ref t; }

        if (max > min)
        {
            mid = (mid - min) * s / (max - min);
            max = s;
        }
        else
        {
            mid = max = 0;
        }
        min = 0;
    }
}
