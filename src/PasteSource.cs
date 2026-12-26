using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace PocketEQ
{
    // Inspect only the user-selected clipboard item on the STA. Return a
    // detached snapshot for background decoding. Never interpret free text as
    // a path, and only open a file supplied by an explicit FileDrop.
    internal static class PasteSource
    {
        const int MaxBytes=12*1024*1024;

        static Func<PresetSource> Failure(string message)
        {
            return ()=>{ throw new FormatException(message); };
        }

        internal static Func<PresetSource> Capture(IDataObject data)
        {
            if (data==null) return ()=>new PresetSource("","");
            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                var files=data.GetData(DataFormats.FileDrop) as string[];
                if (files==null || files.Length!=1 || string.IsNullOrWhiteSpace(files[0]))
                    return Failure(Lang.T("请一次放入一个文件。"));
                string file=files[0];
                return ()=>PresetSource.Load(file);
            }

            string text=data.GetDataPresent(DataFormats.UnicodeText) ?
                data.GetData(DataFormats.UnicodeText) as string : null;
            bool tooLong=text!=null && text.Length>PeqFile.MaxTextLength;
            if (!tooLong && !string.IsNullOrWhiteSpace(text) && (PeqFile.LooksLike(text) || OfficialShare.Parse(text).Valid))
                return ()=>new PresetSource("",text);

            if (data.GetDataPresent("PNG",false))
            {
                var source=data.GetData("PNG",false);
                var bytes=source as byte[];
                var stream=source as Stream;
                if (stream!=null && stream.CanRead && stream.CanSeek)
                {
                    if (stream.Length>MaxBytes) return Failure(Lang.T("图片需小于 12 MB"));
                    long position=stream.Position;
                    try
                    {
                        stream.Position=0;
                        using(var copy=new MemoryStream()) { stream.CopyTo(copy); bytes=copy.ToArray(); }
                    }
                    finally { stream.Position=position; }
                }
                else if (bytes!=null && bytes.Length<=MaxBytes) bytes=(byte[])bytes.Clone();
                if (bytes!=null && bytes.Length>MaxBytes) return Failure(Lang.T("图片需小于 12 MB"));
                if (bytes!=null && bytes.Length!=0)
                    return ()=> {
                        using(var input=new MemoryStream(bytes,false))
                            return new PresetSource("",ShareImage.ReadStream(input));
                    };
            }
            if (data.GetDataPresent(DataFormats.Bitmap))
            {
                var image=data.GetData(DataFormats.Bitmap) as BitmapSource;
                if (image!=null)
                {
                    var snapshot=image.IsFrozen ? image : image.CloneCurrentValue();
                    if (!snapshot.IsFrozen) snapshot.Freeze();
                    return ()=>new PresetSource("",ShareImage.Read(snapshot));
                }
            }
            if (tooLong) return Failure(Lang.T("剪贴板文字过长，请只复制预设内容。"));
            return ()=>new PresetSource("",text??"");
        }
    }
}
