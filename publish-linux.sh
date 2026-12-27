#!/usr/bin/env bash
# Builds the smallest possible Linux app into artifacts/linux-x64.
# Needs: .NET SDK, clang, cmake, ninja, git, strip, upx 5.2 or newer
# (4.2.4 breaks libSkiaSharp.so). Extra arguments go to "dotnet publish".
set -euo pipefail
cd "$(dirname "$0")"
zxing=$PWD/artifacts/zxing out=$PWD/artifacts/linux-x64
commit=16f1d281f280700abb73ea14b16f6af197a98a09 # v3.2.2, the version ZXingCpp 0.5.6 wraps

# ZXing with only the QR reader, linked into the app instead of shipped next to it.
if [ ! -f "$zxing/build/core/libZXing.a" ]; then
  rm -rf "$zxing"
  git init -q "$zxing"
  git -C "$zxing" fetch -q --depth 1 https://github.com/zxing-cpp/zxing-cpp "$commit"
  git -C "$zxing" checkout -q FETCH_HEAD
  cmake -S "$zxing" -B "$zxing/build" -G Ninja -DCMAKE_BUILD_TYPE=MinSizeRel -DBUILD_SHARED_LIBS=OFF \
    -DCMAKE_POSITION_INDEPENDENT_CODE=ON -DCMAKE_CXX_FLAGS="-ffunction-sections -fdata-sections -fvisibility=hidden" \
    -DZXING_WRITERS=OFF -DZXING_EXAMPLES=OFF -DZXING_ENABLE_1D=OFF -DZXING_ENABLE_AZTEC=OFF \
    -DZXING_ENABLE_DATAMATRIX=OFF -DZXING_ENABLE_MAXICODE=OFF -DZXING_ENABLE_PDF417=OFF
  cmake --build "$zxing/build"
fi

rm -rf "$out"
dotnet publish src/QrNotice -c Release -r linux-x64 -o "$out" -p:StaticZXing="$zxing/build/core/libZXing.a" "$@"
cd "$out"
rm -f ./*.dbg libZXing.so libHarfBuzzSharp.so # linked in; taken from the system
strip --strip-unneeded libSkiaSharp.so
chmod +x libSkiaSharp.so
upx -q --best --lzma QrNotice libSkiaSharp.so
