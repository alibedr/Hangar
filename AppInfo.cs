using System.Reflection;
using System.Runtime.InteropServices;

// Bu bilgiler Hangar.exe → sağ tık → Özellikler → Ayrıntılar sekmesinde görünür.
[assembly: AssemblyTitle("Hangar")]
[assembly: AssemblyDescription("Hangar — uygulama merkezi: şirket içi uygulamaları tek yerden açar")]
[assembly: AssemblyCompany("Ali Bedir")]
[assembly: AssemblyProduct("Hangar")]
[assembly: AssemblyCopyright("© 2026 Ali Bedir")]
[assembly: ComVisible(false)]
// Sürümleme (docs/versioning.md): main'e her birleştirmede sürüm, ürün sahibinin onayladığı numaraya yükseltilir.
// Aşağıdaki üç öznitelik ve AppInfo.Version birlikte değişir; main derlemesi "vX.Y" etiketiyle kendiliğinden yayınlanır.
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2")]
// Test projesi (HangarTests) iç sınıflara ve test kancalarına erişebilsin
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("HangarTests")]

namespace Hangar
{
    /// <summary>Uygulamanın adı, sürümü ve geliştiricisi. İsim değişecekse yalnız burası (ve yukarıdaki öznitelikler) değişir.</summary>
    public static class AppInfo
    {
        public const string Name = "Hangar";
        /// <summary>Ayarların tutulduğu %APPDATA% alt klasörü (ASCII; isim değişse de sabit kalmalı).</summary>
        public const string DataFolder = "Hangar";
        public const string Tagline = "Uygulama merkezi";
        /// <summary>Kullanıcıya görünen sürüm. CI bu satırı okur: biçimi değiştirmeyin.</summary>
        public const string Version = "0.2";

        public const string Author = "Ali Bedir";
        public const string Year = "2026";

        public static string Signature { get { return Name + " v" + Version + "  ·  Geliştiren: " + Author; } }
        public static string Copyright { get { return "© " + Year + " " + Author + ". Tüm hakları saklıdır."; } }
    }
}
