using System;
using System.IO;
using System.Linq;
using System.Text;

namespace PocketEQ
{
    // The editor handoff contains only canonical PEQ values. A custom set can
    // additionally supply explicit display labels, never paths or source names.
    internal sealed class ListeningPage
    {
        readonly string presets, captions;
        readonly bool english;

        // With no handoff the player uses the original three public examples.
        internal ListeningPage(bool useEnglish) { english=useEnglish; }

        internal ListeningPage(PeqFile draft,PeqFile original,PeqFile comparison,bool useEnglish)
            : this(useEnglish)
        {
            string first=draft.ToText();
            string second=original==null ? null : original.ToText();
            string third=comparison==null ? null : comparison.ToText();
            if (first==second) second=null;
            if (third==first || third==second) third=null;
            presets=Encode(first)+","+Encode(second)+","+Encode(third);
        }

        static string Encode(string text)
        {
            return text==null ? "" : Convert.ToBase64String(Encoding.ASCII.GetBytes(text));
        }

        internal static string LabelError(string[] labels,bool useEnglish)
        {
            if (labels.Any(s=>string.IsNullOrWhiteSpace(s) || s.Length>96 || Prefs.TextLength(s.Trim())>12 || s.Any(char.IsControl)))
                return Lang.T("每档显示名请填 1–12 个字。");
            if (labels.Select(s=>s.Trim()).Concat(new[]{useEnglish ? "Flat" : "原声"})
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count()!=labels.Length+1)
                return Lang.T("请为每一档使用不同的显示名。");
            return "";
        }

        internal ListeningPage(PeqFile[] files,string[] labels,bool useEnglish) : this(useEnglish)
        {
            if (files.Length<1 || files.Length>3 || files.Length!=labels.Length ||
                files.Any(f=>f==null || f.Count==0) || LabelError(labels,useEnglish)!="")
                throw new ArgumentException("Invalid listening set");
            presets=string.Join(",",files.Select(f=>Encode(f.ToText())));
            captions=string.Join(",",labels.Select(s=>Convert.ToBase64String(Encoding.UTF8.GetBytes(s.Trim()))));
        }

        static string Data(string name,string type)
        {
            using(var stream=Asset.Get("Player."+name))
            using(var buffer=new MemoryStream())
            {
                stream.CopyTo(buffer);
                return "data:"+type+";base64,"+Convert.ToBase64String(buffer.ToArray());
            }
        }

        static string Section(string source,string start,string end)
        {
            int first=source.IndexOf(start,StringComparison.Ordinal);
            if (first<0) throw new InvalidDataException("Player template start");
            int last=source.IndexOf(end,first,StringComparison.Ordinal);
            if (last<0) throw new InvalidDataException("Player template end");
            return source.Substring(first,last-first+end.Length);
        }

        internal byte[] Render()
        {
            string shell=Asset.Text(english?"Player.index.html":"Player.zh.html");
            string body=Section(shell,"<svg class=\"symbols\"","</svg>")+
                "<header class=\"wrap top\">"+Section(shell,"<a class=\"brand\"","</a>")+
                "<span class=\"local-badge\">"+(english?"Offline player":"本机试听")+"</span></header>"+
                "<main>"+Section(shell,"<section class=\"wrap hero\"","</section>")+"</main>";
            foreach (string name in new[]{"mark","plinth","arm"})
                body=body.Replace("assets/images/"+name+".svg",Data(name+".svg","image/svg+xml"));
            body=body.Replace("src=\"loop.mp3\"","src=\""+Data("loop.mp3","audio/mpeg")+"\"");
            string css=Asset.Text("Player.experience.css").Replace("dm-sans.woff2",Data("dm-sans.woff2","font/woff2"));
            var page=new StringBuilder("<!doctype html><html lang=\"");
            page.Append(english?"en":"zh-CN");
            page.Append("\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            page.Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; base-uri 'none'; connect-src 'none'; ");
            page.Append("img-src data:; media-src data: blob:; font-src data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'\">");
            if (presets!=null) page.Append("<meta name=\"tonedeck-presets\" content=\"").Append(presets).Append("\">");
            if (captions!=null) page.Append("<meta name=\"tonedeck-labels\" content=\"").Append(captions).Append("\">");
            page.Append("<title>ToneDeck</title><style>").Append(css).Append("</style></head><body class=\"offline\">");
            page.Append(body);
            foreach (string name in new[]{"tunings","waveform","peq","bank","chart","segment","compare","fine","listen"})
            {
                string code=Asset.Text("Player."+name+".js");
                if (code.IndexOf("</script",StringComparison.OrdinalIgnoreCase)>=0)
                    throw new InvalidDataException("Embedded script contains closing tag");
                page.Append("<script>").Append(code).Append("</script>");
            }
            page.Append("<template id=\"licenses\">");
            page.Append(System.Net.WebUtility.HtmlEncode(Asset.Text("Player.LICENSE")+"\n"+Asset.Text("Player.OFL")));
            page.Append("</template></body></html>");
            return Encoding.UTF8.GetBytes(page.ToString());
        }
    }

    // Only remove the exact unmodified file created by this instance. A browser
    // can keep using the page after load because all resources are inline.
    internal sealed class PreviewFiles : IDisposable
    {
        sealed class Owned
        {
            internal string FileName;
            internal DateTime Written;
            internal long Length;

            internal void Remove()
            {
                try
                {
                    var info=new FileInfo(FileName);
                    if (info.Exists && info.LastWriteTimeUtc==Written && info.Length==Length &&
                        (info.Attributes & FileAttributes.ReparsePoint)==0) info.Delete();
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        readonly string folder;
        Owned previous;
        internal PreviewFiles(string root) { folder=root; }

        internal void Show(ListeningPage page,Action<string> display)
        {
            byte[] bytes=page.Render();
            string path=Path.Combine(folder,"ToneDeck-"+Guid.NewGuid().ToString("N")+".html");
            using (var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                stream.Write(bytes,0,bytes.Length);
            var current=new Owned { FileName=path, Written=File.GetLastWriteTimeUtc(path), Length=bytes.Length };
            try { display(path); }
            catch { current.Remove(); throw; }
            if (previous!=null) previous.Remove();
            previous=current;
        }

        public void Dispose()
        {
            if (previous!=null) previous.Remove();
            previous=null;
        }
    }
}
