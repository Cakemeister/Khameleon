#!/usr/bin/env bash
# Builds Khameleon's FFmpeg shared libraries from the pinned upstream source on Linux or macOS.
#
#   scripts/ffmpeg/build-ffmpeg.sh [--clean] [--target=<rid>]
#
# Output: artifacts/ffmpeg/<rid>/install/lib  (rid = linux-x64, linux-arm64, osx-arm64; Intel Macs are not supported),
# which Khameleon's FFmpeg loader probes automatically when run from the repository. The folder holds one
# real file per library, named the way the loader and the other libraries look for it (libavcodec.so.62 on
# Linux, libavcodec.62.dylib on macOS), so it can be committed and copied without symbolic links.
#
# --target builds for another CPU of the same OS: linux-arm64 on an x86-64 Linux machine (needs
# gcc-aarch64-linux-gnu), or osx-arm64 on an Intel Mac. Without it the build is for this machine.
# macOS builds target macOS 11 or later unless MACOSX_DEPLOYMENT_TARGET says otherwise.
#
# Requirements: a C compiler (gcc or clang), make, curl or wget, tar, and on x86-64 also nasm.
#   Debian/Ubuntu: sudo apt install build-essential nasm curl
#   Fedora:        sudo dnf install gcc make nasm curl
#   Arch:          sudo pacman -S base-devel nasm curl
#   macOS:         xcode-select --install && brew install nasm
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd "$script_dir/../.." && pwd)"

clean=0
target_rid=""
for argument in "$@"
do
    case "$argument" in
        --clean) clean=1 ;;
        --target=*) target_rid="${argument#--target=}" ;;
        *) echo "Unknown option: $argument" >&2; exit 2 ;;
    esac
done

# shellcheck source=source.env
source "$script_dir/source.env"

case "$(uname -s)" in
    Linux) os_name=linux ;;
    Darwin) os_name=osx ;;
    *) echo "Unsupported OS $(uname -s); use build-ffmpeg.ps1 on Windows." >&2; exit 1 ;;
esac

case "$(uname -m)" in
    x86_64|amd64) arch_name=x64 ;;
    aarch64|arm64) arch_name=arm64 ;;
    *) echo "Unsupported CPU architecture $(uname -m)." >&2; exit 1 ;;
esac

host_arch_name="$arch_name"
if [ -n "$target_rid" ]
then
    case "$target_rid" in
        "$os_name"-x64) arch_name=x64 ;;
        "$os_name"-arm64) arch_name=arm64 ;;
        *) echo "Cannot build $target_rid on $os_name-$host_arch_name: --target must be $os_name-x64 or $os_name-arm64." >&2; exit 2 ;;
    esac
fi

rid="$os_name-$arch_name"
ffmpeg_root="$repo_root/artifacts/ffmpeg"
source_cache="$ffmpeg_root/source"
tarball="$source_cache/ffmpeg-$FFMPEG_COMMIT.tar.gz"
source_dir="$source_cache/FFmpeg-$FFMPEG_COMMIT"
build_dir="$ffmpeg_root/$rid/build"
install_dir="$ffmpeg_root/$rid/install"

require_tool()
{
    if ! command -v "$1" > /dev/null 2>&1
    then
        echo "Required tool '$1' was not found. $2" >&2
        exit 1
    fi
}

require_tool make "Install GNU make (see the requirements at the top of this script)."
require_tool tar "Install tar."
if ! command -v cc > /dev/null 2>&1 && ! command -v gcc > /dev/null 2>&1 && ! command -v clang > /dev/null 2>&1
then
    echo "No C compiler was found. Install gcc or clang (on macOS: xcode-select --install)." >&2
    exit 1
fi

cross_prefix=""
if [ "$os_name" = "linux" ] && [ "$arch_name" != "$host_arch_name" ]
then
    if [ "$arch_name" = "arm64" ]
    then
        cross_prefix="aarch64-linux-gnu-"
    else
        cross_prefix="x86_64-linux-gnu-"
    fi
    require_tool "${cross_prefix}gcc" "Install a cross compiler for $rid (Debian/Ubuntu: sudo apt install gcc-${cross_prefix%-})."
fi

if [ "$arch_name" = "x64" ]
then
    require_tool nasm "FFmpeg's x86 SIMD code needs NASM (apt/dnf/pacman install nasm, or brew install nasm)."
fi

sha256_of()
{
    if command -v sha256sum > /dev/null 2>&1
    then
        sha256sum "$1" | cut -d' ' -f1
    else
        shasum -a 256 "$1" | cut -d' ' -f1
    fi
}

mkdir -p "$source_cache"
if [ ! -f "$tarball" ]
then
    url="https://github.com/FFmpeg/FFmpeg/archive/$FFMPEG_COMMIT.tar.gz"
    echo "Downloading $url"
    if command -v curl > /dev/null 2>&1
    then
        curl -fL --retry 3 -o "$tarball.partial" "$url"
    else
        require_tool wget "Install curl or wget."
        wget -O "$tarball.partial" "$url"
    fi
    mv "$tarball.partial" "$tarball"
fi

actual_sha256="$(sha256_of "$tarball")"
if [ "$actual_sha256" != "$FFMPEG_SHA256" ]
then
    echo "SHA-256 mismatch for $tarball" >&2
    echo "  expected $FFMPEG_SHA256" >&2
    echo "  actual   $actual_sha256" >&2
    echo "Delete the file and rerun to download it again." >&2
    exit 1
fi

if [ ! -f "$source_dir/configure" ]
then
    echo "Extracting $tarball"
    tar -xzf "$tarball" -C "$source_cache"
fi

if [ "$clean" -eq 1 ]
then
    rm -rf "$build_dir" "$install_dir"
fi

configure_options=()
while IFS= read -r line || [ -n "$line" ]
do
    line="${line%$'\r'}"
    case "$line" in
        ''|'#'*) continue ;;
    esac
    configure_options+=("$line")
done < "$script_dir/configure-options.txt"

# Software decoding only: keep the libraries free of whatever optional system libraries (X11, VAAPI, zlib, ...)
# happen to be installed on the build machine, but keep threading, which is part of the autodetect set.
platform_options=(--disable-autodetect --enable-pthreads)
if [ "$os_name" = "osx" ]
then
    # Let the dylibs find each other next to themselves rather than at this machine's absolute install path.
    platform_options+=("--install-name-dir=@loader_path")
    export MACOSX_DEPLOYMENT_TARGET="${MACOSX_DEPLOYMENT_TARGET:-11.0}"
fi

if [ "$arch_name" != "$host_arch_name" ]
then
    if [ "$arch_name" = "arm64" ]
    then
        ffmpeg_arch=aarch64
    else
        ffmpeg_arch=x86_64
    fi
    platform_options+=(--enable-cross-compile "--arch=$ffmpeg_arch")
    if [ "$os_name" = "osx" ]
    then
        platform_options+=(--target-os=darwin "--extra-cflags=-arch $ffmpeg_arch" "--extra-ldflags=-arch $ffmpeg_arch")
    else
        platform_options+=(--target-os=linux "--cross-prefix=$cross_prefix")
    fi
fi

mkdir -p "$build_dir"
cd "$build_dir"
"$source_dir/configure" \
    --prefix="$install_dir" \
    "${configure_options[@]}" \
    "${platform_options[@]}"

job_count="$(getconf _NPROCESSORS_ONLN 2> /dev/null || sysctl -n hw.ncpu 2> /dev/null || echo 4)"
make -j"$job_count"
make install

# Leave exactly one real file per library under the name the loader opens and the libraries link against
# (their SONAME / install name): libavcodec.so.62 or libavcodec.62.dylib. make install creates that name as a
# symbolic link to the fully versioned file, plus an unversioned development link; neither is needed to run.
lib_dir="$install_dir/lib"
for library in avutil swscale avcodec avformat
do
    runtime_name=""
    for candidate in "$lib_dir"/lib"$library".so.* "$lib_dir"/lib"$library".*.dylib
    do
        [ -e "$candidate" ] || continue
        base_name="$(basename "$candidate")"
        if [[ "$base_name" =~ ^lib$library\.so\.[0-9]+$ ]] || [[ "$base_name" =~ ^lib$library\.[0-9]+\.dylib$ ]]
        then
            runtime_name="$base_name"
        fi
    done

    if [ -z "$runtime_name" ]
    then
        echo "make install produced no runtime library for $library in $lib_dir" >&2
        exit 1
    fi

    if [ -L "$lib_dir/$runtime_name" ]
    then
        cp -L "$lib_dir/$runtime_name" "$lib_dir/$runtime_name.tmp"
        rm -f "$lib_dir/$runtime_name"
        mv "$lib_dir/$runtime_name.tmp" "$lib_dir/$runtime_name"
    fi

    for other in "$lib_dir"/lib"$library".so* "$lib_dir"/lib"$library".*dylib
    do
        [ -e "$other" ] || [ -L "$other" ] || continue
        if [ "$(basename "$other")" != "$runtime_name" ]
        then
            rm -f "$other"
        fi
    done
done

cp "$source_dir/COPYING.LGPLv2.1" "$install_dir/LICENSE.LGPLv2.1.txt"
{
    echo "FFmpeg (LGPL v2.1 or later) built for Khameleon."
    echo "Source: https://github.com/FFmpeg/FFmpeg/tree/$FFMPEG_COMMIT"
    echo "Archive SHA-256: $FFMPEG_SHA256"
    echo "Configure options: ${configure_options[*]} ${platform_options[*]}"
} > "$install_dir/FFMPEG_SOURCE.txt"

echo ""
echo "FFmpeg libraries for $rid are in $install_dir/lib"
