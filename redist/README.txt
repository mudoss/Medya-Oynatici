Icaros 3.3.6 (Xanashi / Tabibito Technology) - Windows Explorer thumbnails for mkv and other formats Windows cannot do.

Icaros\ holds the UNMODIFIED 64-bit files of the thumbnail provider (IcarosThumbnailProvider.dll and the DLLs it loads: IcarosCache,
avcodec, avformat, avutil, swscale, libunarr) taken from the official installer Icaros_v3.3.6.exe
(https://github.com/Xanashi/Icaros/releases, tag v3.3.6), together with its license files (Licenses\).
The permission to include them in this program was obtained by the owner of this project.

build.ps1 puts the folder into the setup payload; the setup copies it next to the program (Icaros\64-bit) and registers the provider
with "regsvr32 /s" (Icaros' documented manual registration). The default file type list of the provider is used
(mkv, webm, ogm, ogv, flv, rm, ... ; Windows does mp4 and the like itself). Uninstalling runs "regsvr32 /u /s" and removes the folder.
