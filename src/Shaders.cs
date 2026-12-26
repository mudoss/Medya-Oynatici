using System;
using System.IO;
using System.Text;

namespace VideoPlayerDark
{
    /// <summary>
    /// Small mpv user shaders (GLSL hook files). They run on the GPU after scaling, so they cost almost nothing:
    /// sharpening, and horizontal / vertical mirroring. They are written to the settings folder at start-up.
    /// </summary>
    internal static class Shaders
    {
        public const string SharpenFile = "sharpen.glsl";
        public const string FlipHFile = "flip-h.glsl";
        public const string FlipVFile = "flip-v.glsl";

        // Unsharp mask on luma only (no colour fringes): output = pixel + (pixel - average of the 4 neighbours) * amount
        const string Sharpen =
@"//!HOOK OUTPUT
//!BIND HOOKED
//!DESC Sharpen (luma unsharp mask)

vec4 hook()
{
    vec4 c = HOOKED_texOff(vec2(0.0, 0.0));
    vec3 n = HOOKED_texOff(vec2(0.0, -1.0)).rgb;
    vec3 s = HOOKED_texOff(vec2(0.0, 1.0)).rgb;
    vec3 w = HOOKED_texOff(vec2(-1.0, 0.0)).rgb;
    vec3 e = HOOKED_texOff(vec2(1.0, 0.0)).rgb;
    vec3 k = vec3(0.299, 0.587, 0.114);
    float blur = dot((n + s + w + e) * 0.25, k);
    float diff = dot(c.rgb, k) - blur;
    c.rgb = clamp(c.rgb + vec3(diff * AMOUNT), 0.0, 1.0);
    return c;
}
";

        const string FlipH =
@"//!HOOK OUTPUT
//!BIND HOOKED
//!DESC Flip horizontally

vec4 hook()
{
    return HOOKED_tex(vec2(1.0 - HOOKED_pos.x, HOOKED_pos.y));
}
";

        const string FlipV =
@"//!HOOK OUTPUT
//!BIND HOOKED
//!DESC Flip vertically

vec4 hook()
{
    return HOOKED_tex(vec2(HOOKED_pos.x, 1.0 - HOOKED_pos.y));
}
";

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VideoPlayerDark", "shaders"); }
        }

        public static string PathOf(string file) { return Path.Combine(Dir, file); }

        /// <summary>
        /// The sharpen shader for a strength of 1..200 % (50 % = the former fixed strength, 100 % = the former maximum). Each strength is its own small file,
        /// because the engine keeps a shader file it has read and would not notice a changed file under the same name.
        /// </summary>
        public static string SharpenPath(int percent)
        {
            percent = Math.Max(1, Math.Min(200, percent));
            string file = "sharpen-" + percent.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".glsl";
            double amount = percent / 100.0 * 1.6;
            try
            {
                Directory.CreateDirectory(Dir);
                Write(file, Sharpen.Replace("AMOUNT", amount.ToString("0.0###", System.Globalization.CultureInfo.InvariantCulture)));
            }
            catch { }
            return PathOf(file);
        }

        public static void Ensure()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                Write(FlipHFile, FlipH);
                Write(FlipVFile, FlipV);
            }
            catch { }
        }

        static void Write(string file, string text)
        {
            string p = PathOf(file);
            text = text.Replace("\r\n", "\n");
            if (File.Exists(p) && File.ReadAllText(p) == text) return;
            File.WriteAllText(p, text, new UTF8Encoding(false));
        }
    }
}
