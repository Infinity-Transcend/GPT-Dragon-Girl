using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal sealed class ChatSticker
    {
        internal readonly string Group, Id, Title, FileName;
        static readonly Regex Entry = new Regex(@"^(\d{2}-\w+)/(\d{3})-([\w！？]+)\.png$");

        ChatSticker(string root, string relative, Match match)
        {
            Group=match.Groups[1].Value.Substring(3);
            Id=match.Groups[2].Value;
            Title=match.Groups[3].Value;
            FileName=Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar));
        }

        internal static List<ChatSticker> Read(string root)
        {
            var items=new List<ChatSticker>();
            var ids=new HashSet<string>();
            foreach(string relative in File.ReadAllLines(Path.Combine(root,"catalog.txt"))) {
                var match=Entry.Match(relative);
                if(!match.Success || !ids.Add(match.Groups[2].Value))
                    throw new InvalidDataException("表情索引有缺失或重复，请重新解压测试包。");
                items.Add(new ChatSticker(root,relative,match));
            }
            return items;
        }

        internal bool Matches(string group,string search)
        {
            return (group==null || Group==group) && (Title.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0 ||
                Id.Contains(search) || Group.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0);
        }

        internal BitmapImage Load(int width)
        {
            using(var stream=File.OpenRead(FileName)) return Decode(stream,width);
        }

        static BitmapImage Decode(Stream stream,int width)
        {
            var image=new BitmapImage();
            image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
            if(width>0) image.DecodePixelWidth=width;
            image.StreamSource=stream;
            image.EndInit();image.Freeze();
            return image;
        }

        internal DataObject FileTransfer()
        {
            if(!File.Exists(FileName)) throw new FileNotFoundException("找不到这张表情图，请重新解压测试包。",FileName);
            var data=new DataObject();
            data.SetFileDropList(new StringCollection { FileName });
            return data;
        }

        internal DataObject ImageTransfer()
        {
            byte[] bytes=File.ReadAllBytes(FileName);
            var data=new DataObject();
            data.SetData("PNG",new MemoryStream(bytes,false),false);
            data.SetData("image/png",new MemoryStream(bytes,false),false);
            using(var stream=new MemoryStream(bytes,false)) {
                var image=Decode(stream,0);
                data.SetImage(image);
                // Some chat editors accept only CF_DIB. Supply an opaque white matte
                // for those older clients and the untouched PNG for transparent paste.
                data.SetData(DataFormats.Dib,ClipboardDib(image),false);
            }
            return data;
        }

        static MemoryStream ClipboardDib(BitmapSource image)
        {
            var pixels=new FormatConvertedBitmap(image,PixelFormats.Pbgra32,null,0);
            int width=pixels.PixelWidth,height=pixels.PixelHeight;
            int stride=(width*3+3)&~3;
            var input=new byte[width*height*4];
            pixels.CopyPixels(input,width*4,0);
            var result=new MemoryStream(40+stride*height);
            var writer=new BinaryWriter(result);
            writer.Write(40);writer.Write(width);writer.Write(height);
            writer.Write((short)1);writer.Write((short)24);writer.Write(0);writer.Write(stride*height);
            writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
            byte[] row=new byte[stride];
            for(int y=height-1;y>=0;y--) {
                for(int x=0;x<width;x++){
                    int at=(y*width+x)*4,white=255-input[at+3];
                    for(int c=0;c<3;c++) row[x*3+c]=(byte)Math.Min(255,input[at+c]+white);
                }
                writer.Write(row);
            }
            writer.Flush();result.Position=0;return result;
        }
    }
}
