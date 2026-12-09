# 澹佺焊杞崲鍣?路 Wallpaper Forge

鎶?Wallpaper Engine 鐨勫绾稿寘锛坄.mpkg` / `.pkg`锛夎浆鎹㈡垚鏅€?**MP4 瑙嗛**銆?*MP3 闊抽**銆?*GIF 鍔ㄥ浘** 鎴?**灏侀潰 PNG**銆?
Windows 10/11 路 WinForms (.NET 8) 路 鍗曟枃浠跺す鍏嶅畨瑁?路 鑷甫 ffmpeg銆?
![鐣岄潰](screenshots/v1.2-鐣岄潰.png)

## 鐗规€?
- 鎷栨嫿鎴栧弻鍑?`.mpkg` / `.pkg` 鍗冲彲鍔犲叆闃熷垪锛屾敮鎸佹壒閲忋€佹敮鎸佸祵濂楀寘
- MP4锛氬寘鍐呮湰鏉ュ氨鏄棰戞椂鐩存帴**鏃犳崯鐩村嚭**锛堜笉閲嶆柊缂栫爜锛?0 绉掔礌鏉?0.2 绉掑畬鎴愶級锛涢渶瑕佹敼鍒嗚鲸鐜?鐢昏川鏃舵墠璧?libx264
- MP3锛氭娊鍙栭煶杞紱娌℃湁闊宠建鐨勫绾镐細鏄庣‘鎻愮ず鑰屼笉鏄潤榛樺け璐?- GIF锛氫紭鍏堜娇鐢ㄥ寘鍐?`preview.gif`锛屽惁鍒欎粠瑙嗛杞爜锛堝彲璁惧抚鐜?瀹藉害锛?- 娣辫壊鐣岄潰鍏ㄩ儴鑷粯锛堝垪琛ㄣ€佷笅鎷夈€佸垎娈垫寜閽€佽繘搴︽潯锛夛紝鏃犵涓夋柟 UI 渚濊禆
- **鏄惧崱瑙ｇ爜**锛圖XVA2/D3D11VA锛夛細鑷姩鎺㈡祴锛岃В涓嶄簡灏遍€€鍥炶蒋瑙ｏ紱4K60 澹佺焊鍖?CPU 鍗犵敤浠?79% 闄嶅埌 32%
- **鎬ц兘妗ｄ綅**锛氱敾璐?/ 骞宠　锛堥粯璁わ級/ 鐪佺數锛屽彧鍔ㄧ紪鐮侀璁句笌绾跨▼锛屼笉鏀圭敾闈㈠昂瀵?- 鍛戒护琛屾ā寮忓彲鐢ㄤ簬鑴氭湰鎵瑰鐞嗭紝鏃ュ織鍐欏埌杈撳嚭鐩綍 `convert.log`

## 鐩綍

```
src/WallpaperForge/
  Program.cs       鍏ュ彛锛?-shot / 鎷栧叆鏂囦欢 / CLI / GUI 鍥涚鍒嗘敮锛?  MainForm.cs      涓荤獥鍙ｄ笌甯冨眬
  Theme.cs         娣辫壊鎺т欢搴擄紙Card/FlatButton/Segmented/DarkSelect/DarkCheck鈥︼級
  PkgArchive.cs    .mpkg / .pkg 瀹瑰櫒瑙ｆ瀽锛圵allpaper Engine 鑷爺 PKGM 鏍煎紡锛屼笉鏄?zip锛?  MediaInfo.cs     ffprobe 鍏冩暟鎹?  Converter.cs     杞崲娴佹按绾?  Ffmpeg.cs        ffmpeg 瀹氫綅涓庤皟鐢?  Cli.cs           鍛戒护琛屾ā寮?  Shot.cs          绂诲睆鎴浘鑷锛?-shot锛?dist/              鍙戝竷浜х墿锛坋xe + ffmpeg + 浣跨敤璇存槑锛?```

## 鏋勫缓

```powershell
cd src/WallpaperForge
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o ..\..\dist
```

`dist` 閲岄渶瑕佹斁杩?`ffmpeg.exe` / `ffprobe.exe`锛堝彲鐢ㄧ幆澧冨彉閲?`WALLPAPERFORGE_FFMPEG` 鎸囧悜鍒锛夈€?
## 鍛戒护琛?
```powershell
澹佺焊杞崲鍣?exe "D:\a.mpkg" --format mp4 --short-side 720 -o D:\out
澹佺焊杞崲鍣?exe "D:\a.mpkg" --info          # 鍙湅淇℃伅
澹佺焊杞崲鍣?exe --shot preview.png          # 绂诲睆娓叉煋鐣岄潰锛屼究浜庢棤浜哄€煎畧鑷
```

鍙傛暟瑙?`dist/浣跨敤璇存槑.txt`銆?
## v1.1 路 杩涘害涓庡墿浣欐椂闂?
杞崲鏃跺簳閮ㄤ細瀹炴椂鏄剧ず鏁翠綋杩涘害鏉°€佺櫨鍒嗘瘮銆佸綋鍓嶅寘涓庨樁娈点€佺紪鐮佸€嶉€熷拰鍓╀綑鏃堕棿浼扮畻锛?浠诲姟鏍忓浘鏍囦笂涔熸湁鍚屾牱杩涘害锛岄殢鏃跺彲浠ャ€屽彇娑堣浆鎹€嶃€?
## v1.2 路 鎬ц兘锛氱‖瑙?+ 涓夋。

4K60 鐨勫寘绾蒋浠惰В鐮佽鍚?9 涓牳銆?.2 鐗堟妸瑙ｇ爜浜ょ粰鏄惧崱锛堟帰娴嬪け璐ヨ嚜鍔ㄥ洖閫€锛夛紝
鍐嶆寜銆岀敾璐?/ 骞宠　 / 鐪佺數銆嶈皟缂栫爜棰勮锛屽苟璁?ffmpeg 浠?BelowNormal 浼樺厛绾ц繍琛屻€?
| 鏂规锛?K60鈫?20p锛?0 绉掞級 | 鑰楁椂 | CPU 鍗犵敤 | 浣撶Н |
|---|---|---|---|
| 鏃х増 杞В + medium | 17.2 s | 77% | 9.28 MB |
| 鐢昏川 纭В + medium | 16.1 s | 47% | 9.28 MB |
| 骞宠　 纭В + veryfast锛堥粯璁わ級 | 17.1 s | 20% | 6.13 MB |
| 鐪佺數 纭В + veryfast | 17.1 s | 15% | 5.37 MB |

鐪熷疄 3 GB / 7 鍒嗛挓 4K60 鍖咃細254.7 s路79%路174 MB 鈫?207.3 s路32%路124.6 MB銆?缁嗚妭涓庢帹瀵艰 浼樺寲鏂规.md锛涢€冪敓寮€鍏筹細鐜鍙橀噺 WF_NO_HW=1 寮哄埗杞В銆