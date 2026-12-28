#!/usr/bin/env bash
# Build unmodified FFmpeg for win64, with replaceable DLLs. Run in a fresh build directory.
# Usage: bash Build-FFmpeg326.sh /path/to/ffmpeg-8.1.3 /path/to/empty-prefix
set -eu
src=$(cd "$1" && pwd); prefix=$(mkdir -p "$2" && cd "$2" && pwd)
export LC_ALL=C
"$src/configure" --prefix="$prefix" --target-os=mingw32 --arch=x86_64 --enable-cross-compile --cross-prefix=x86_64-w64-mingw32- --cc=x86_64-w64-mingw32-clang --cxx=x86_64-w64-mingw32-clang++ --disable-autodetect --disable-network --disable-gpl --disable-version3 --disable-nonfree --disable-static --enable-shared --disable-debug --disable-doc --disable-x86asm --disable-inline-asm --disable-avdevice --disable-ffplay --disable-everything --enable-ffmpeg --enable-ffprobe --enable-protocol=file,pipe --enable-demuxer=mov,matroska,avi,asf,flv,mpegps,mpegts,ogg,wav,mp3,aac,flac,gif,flv,srt,webvtt,image2,rawvideo --enable-muxer=mov,mp4,matroska,avi,wav,srt,webvtt,image2,gif,null,rawvideo --enable-parser=gif,h264,hevc,mpeg4video,mpegaudio,aac,flac,opus,vp8,vp9,av1,mpegvideo,ac3 --enable-decoder=h264,hevc,mpeg4,mpeg1video,mpeg2video,mjpeg,bmp,gif,vp8,vp9,wmv2,wmv3,vc1,flv,aac,mp3,mp3float,flac,opus,vorbis,pcm_s16le,pcm_s24le,pcm_s32le,pcm_f32le,pcm_u8,ac3,eac3,wmav1,wmav2,subrip,webvtt,movtext,ass,ssa,rawvideo --enable-encoder=mjpeg,mpeg4,gif,pcm_s16le,subrip,webvtt,movtext,rawvideo --enable-filter=scale,format,aformat,aresample,atrim,trim,select,showinfo,setpts,asetpts,fps,anull,null,rotate,transpose,hflip,vflip --enable-swscale --enable-swresample
"${MAKE:-make}" -j"${JOBS:-6}"
"${MAKE:-make}" install
