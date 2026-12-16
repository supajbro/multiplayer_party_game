param([string]$Source = "$PSScriptRoot/../../.codex-attachments/dbaef652-d07c-43a2-8f3d-3ff6a96867f7/bed04293-9d69-4eab-8682-7c4ce96aeeeb/1000016014.png")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$output = [IO.Path]::GetFullPath("$PSScriptRoot/../public/showmen")
[IO.Directory]::CreateDirectory($output) | Out-Null
Copy-Item -LiteralPath $Source -Destination "$output/reference.png"
Add-Type -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives,System.Private.Windows.GdiPlus,System.Private.Windows.Core -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
public static class ShowmenExtract {
  public static void Run(string source,string output) {
    using(var src=new Bitmap(source)) {
      if(src.Width!=1280 || src.Height!=720) throw new Exception("Expected original 1280x720 artwork");
      foreach(string part in new[]{"title","games"}) {
        using(var art=new Bitmap(1280,720,PixelFormat.Format32bppArgb))
        using(var face=new Bitmap(1280,720,PixelFormat.Format32bppArgb))
        using(var edge=new Bitmap(1280,720,PixelFormat.Format32bppArgb)) {
          int top=part=="title"?253:390, bottom=part=="title"?368:428;
          for(int y=top;y<bottom;y++) for(int x=110;x<1190;x++) {
            var c=src.GetPixel(x,y);
            double l=Math.Max(c.R,Math.Max(c.G,c.B));
            // Exclude the photographed flare beyond the N's physical contour.
            double right=1182-(y-256)*0.405;
            if(part=="title" && (x>right || y>366)) continue;
            if(part=="games" && (x<428 || x>853)) continue;
            // Preserve source RGB. Masks are response maps, not replacement glyphs.
            art.SetPixel(x,y,Color.FromArgb(255,c.R,c.G,c.B));
            int a=(int)(255*Math.Pow(Math.Max(0,(l-7)/248),0.65));
            face.SetPixel(x,y,Color.FromArgb(a,255,255,255));
            int e=(int)(255*Math.Pow(Math.Max(0,(l-30)/225),1.8));
            edge.SetPixel(x,y,Color.FromArgb(e,210,230,255));
          }
          art.Save(Path.Combine(output,part+".png"),ImageFormat.Png);
          face.Save(Path.Combine(output,part+"-mask.png"),ImageFormat.Png);
          edge.Save(Path.Combine(output,part+"-specular.png"),ImageFormat.Png);
        }
      }
    }
  }
}
'@
[ShowmenExtract]::Run([IO.Path]::GetFullPath($Source), $output)
Write-Output "Extracted original RGB layers and luminance-weighted surface / bevel response masks to $output"
