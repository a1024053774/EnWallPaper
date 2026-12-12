#!/usr/bin/env python3
"""Bundle only the album index and original gallery walls, never downloaded works."""
from pathlib import Path
import json
import zipfile

root = Path(__file__).resolve().parents[1]
resources = root / "Sources/WallCore/Resources"
index = resources / "albums.json"
albums = json.loads(index.read_text(encoding="utf-8"))
murals = ["ts-" + album["id"] + ".jpg" for album in albums] + ["ts-1989tv-night.jpg"]
archive = root / "build/Taylor-Swift-Gallery.zip"
archive.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED) as pack:
    pack.write(index, "albums.json")
    for name in murals:
        pack.write(resources / "Atmospheres" / name, "Atmospheres/" + name)
    pack.writestr("README.txt", """EnWallPaper · Taylor Swift  /  Fan edition
在 EnWallPaper 0.2.2 的「扩展」页选择「下载并安装」，也可以将本包的内容解压到下列目录。
Install from Extensions, or extract this archive into the following folder and restart EnWallPaper.

macOS    ~/Library/Application Support/EnWallPaper/Extensions/TaylorSwift/
Windows  %APPDATA%/EnWallPaper/Extensions/TaylorSwift/

素材来源于网络。来源和署名见 albums.json 中的 archive、page 和 credit。
本包仅提供原创展墙和在线目录。在「浏览」页选择专辑，原版与重录版分开展示。照片与唱片封面归各自权利人所有，联网读取。
本项目为非官方粉丝作品，与艺人及唱片公司无关联，未获其背书。请遵守各来源的使用条款。
This unofficial fan project is not affiliated with or endorsed by the artist or labels.
The index links to Taylor Swift Switzerland and Cover Art Archive.
Photos and covers are not included. Rights remain with their owners. See each source for terms.
""")
print(archive, len(albums), "albums,", len(murals), "walls")
