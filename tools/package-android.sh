#!/usr/bin/env bash
# Builds and signs the phone app into dist/Chitra-android.apk. Runs on Linux.
# With --own it makes dist/Chitra-android-own.apk, which starts with the albums in Sources/StartAlbums.local.cs. Git
# ignores that file, and the normal build never contains it.
# Needs the maui-android workload, the Android SDK (ANDROID_HOME) and a JDK (JAVA_HOME).
# The signing key is made on the first run and kept outside the repository. Keep it: a phone takes an update only from
# the same key.
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
sdk=${ANDROID_HOME:-$HOME/Android/Sdk}
name=Chitra-android.apk
[[ ${1:-} == --own ]] && name=Chitra-android-own.apk
java=${JAVA_HOME:-/usr/lib/jvm/java-21-openjdk}
keys=$HOME/.local/share/chitra-bhavan
keystore=$keys/android.keystore
password=$keys/android.password

if [[ ! -f $keystore ]]; then
    (
        umask 077
        mkdir -p "$keys"
        # The same password on two lines: the signing tool reads one line for the key store and the next for the key.
        secret=$(head -c 48 /dev/urandom | base64 | tr -dc 'A-Za-z0-9')
        printf '%s\n%s\n' "$secret" "$secret" > "$password"
        "$java/bin/keytool" -genkeypair -keystore "$keystore" -storetype PKCS12 -alias chitra -keyalg RSA -keysize 4096 \
            -validity 10000 -dname "CN=Chitra" -storepass:file "$password" -keypass:file "$password"
    )
    chmod 600 "$keystore" "$password"
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$root/dist"
(cd "$root" && git ls-files -z --cached --others --exclude-standard | xargs -0 cp --parents -t "$work")
if [[ ${1:-} == --own ]]; then
    cp "$root/Sources/StartAlbums.local.cs" "$work/Sources/"
fi

# file: makes the build read the password itself, so it never shows on a command line or in a log.
(cd "$work" && dotnet publish Android/Chitra.Android.csproj -c Release -v q -o out -maxcpucount:8 \
    -p:AndroidSdkDirectory="$sdk" -p:JavaSdkDirectory="$java" \
    -p:AndroidKeyStore=true -p:AndroidSigningKeyStore="$keystore" -p:AndroidSigningKeyAlias=chitra \
    -p:AndroidSigningStorePass="file:$password" -p:AndroidSigningKeyPass="file:$password")

cp "$work/out/dev.kochar.chitra-Signed.apk" "$root/dist/$name"
tools=$(printf '%s\n' "$sdk"/build-tools/* | sort -V | tail -1)
JAVA_HOME=$java "$tools/apksigner" verify --print-certs "$root/dist/$name"
ls -l "$root/dist/$name"
