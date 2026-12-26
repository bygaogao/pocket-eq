using System.Reflection;
using PocketEQ;

[assembly: AssemblyTitle(Product.Title)]
[assembly: AssemblyProduct(Product.Name)]
[assembly: AssemblyDescription("DX1 II 桌面均衡器 · GitHub @" + Product.User)]
[assembly: AssemblyCompany(Product.Author)]
[assembly: AssemblyCopyright("© " + Product.Author)]
[assembly: AssemblyVersion(Product.Version + ".0")]
[assembly: AssemblyFileVersion(Product.Version + "." + Product.Beta)]
[assembly: AssemblyInformationalVersion(Product.Version + "-beta." + Product.Beta)]
namespace PocketEQ
{
    internal static class Product
    {
        internal const string ShortName = "音色盘";
        internal const string Brand = "ToneDeck";
        internal const string Name = ShortName + " · " + Brand;
        internal const string Exe = Brand + ".exe";
        internal const string Title = Name;
        internal const string Version = "0.11.0";
        internal const string Beta = "3";
        internal const string DisplayVersion = Version + " Beta " + Beta;
        internal const string Author = "不愧是高高";
        internal const string User = "bygaogao";
        internal const string Profile = "https://github.com/" + User;
        internal const string Origin = "https://home.toppingaudio.com";
        internal const string Home = Origin + "/peq";
        internal const string Community = Origin + "/peqs";
        internal const string Shares = Community + "/shares";
        internal const string RunValue = "PocketEQ.bygaogao";
    }
}
