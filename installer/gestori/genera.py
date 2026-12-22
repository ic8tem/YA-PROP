#!/usr/bin/env python3
# YA-PROP - descrizioni per i gestori di pacchetti di Windows 10/11 (winget, Scoop, Chocolatey), generate a ogni Release.
# Uso: genera.py <versione> <cartella con i file .sha256 della Release> <cartella di uscita>
# L'invio ai registri (microsoft/winget-pkgs, bucket Scoop, community.chocolatey.org) NON e' automatico: lo decide IC8TEM.
import json, os, sys
ver, dist, out = sys.argv[1], sys.argv[2], sys.argv[3]
R = 'https://github.com/ic8tem/ya-prop/releases/download/v%s/' % ver
def sha(n):
    return open(os.path.join(dist, n + '.sha256')).read().split()[0].upper()
setup = 'YA-PROP-%s-windows-x64-setup.exe' % ver
zipw = 'YA-PROP-%s-windows-x64-portatile.zip' % ver
desc = ('HF propagation from your station on a layered map: VOACAP quality and reach maps by band, MUF by world area, sporadic E with GIRO '
        'ionosondes, real terrain, KC2G MUF, greyline, NOAA aurora, FT8 activity around you. By Costantino Cerrotta IC8TEM.')
# --- winget (manifest 1.6, tre file); YA-PROP per Windows 7 resta fuori: winget non esiste su Windows 7
w = os.path.join(out, 'winget', 'manifests', 'i', 'ic8tem', 'YA-PROP', ver); os.makedirs(w, exist_ok=True)
open(os.path.join(w, 'ic8tem.YA-PROP.yaml'), 'w').write(
    'PackageIdentifier: ic8tem.YA-PROP\nPackageVersion: %s\nDefaultLocale: en-US\nManifestType: version\nManifestVersion: 1.6.0\n' % ver)
open(os.path.join(w, 'ic8tem.YA-PROP.installer.yaml'), 'w').write(
    'PackageIdentifier: ic8tem.YA-PROP\nPackageVersion: %s\nInstallerType: inno\nScope: user\nInstallModes:\n  - interactive\n  - silent\n'
    'UpgradeBehavior: install\nMinimumOSVersion: 10.0.0.0\nInstallers:\n  - Architecture: x64\n    InstallerUrl: %s%s\n    InstallerSha256: %s\n'
    'ManifestType: installer\nManifestVersion: 1.6.0\n' % (ver, R, setup, sha(setup)))
open(os.path.join(w, 'ic8tem.YA-PROP.locale.en-US.yaml'), 'w').write(
    'PackageIdentifier: ic8tem.YA-PROP\nPackageVersion: %s\nPackageLocale: en-US\nPublisher: ic8tem\nAuthor: Costantino Cerrotta IC8TEM\n'
    'PublisherUrl: https://github.com/ic8tem\nPackageName: YA-PROP\nPackageUrl: https://github.com/ic8tem/ya-prop\nLicense: GPL-3.0\n'
    'LicenseUrl: https://github.com/ic8tem/ya-prop/blob/main/LICENSE\nShortDescription: HF propagation maps from your station\n'
    'Description: %s\nTags:\n  - ham-radio\n  - hf\n  - muf\n  - propagation\n  - voacap\nManifestType: defaultLocale\nManifestVersion: 1.6.0\n' % (ver, desc))
# --- Scoop (zip portatile; YA-PROP.ini, CALL3.TXT e Dati conservati tra un aggiornamento e l'altro)
sc = {'version': ver, 'description': desc, 'homepage': 'https://github.com/ic8tem/ya-prop', 'license': 'GPL-3.0-only',
      'architecture': {'64bit': {'url': R + zipw, 'hash': sha(zipw).lower()}},
      'bin': 'YA-PROP.exe', 'shortcuts': [['YA-PROP.exe', 'YA-PROP']], 'persist': ['Dati', 'YA-PROP.ini'],
      'checkver': 'github', 'autoupdate': {'architecture': {
          '64bit': {'url': 'https://github.com/ic8tem/ya-prop/releases/download/v$version/YA-PROP-$version-windows-x64-portatile.zip'}}}}
os.makedirs(os.path.join(out, 'scoop'), exist_ok=True)
json.dump(sc, open(os.path.join(out, 'scoop', 'ya-prop.json'), 'w'), indent=4)
# --- Chocolatey (sorgenti del pacchetto: choco pack nella cartella)
c = os.path.join(out, 'chocolatey'); os.makedirs(os.path.join(c, 'tools'), exist_ok=True)
open(os.path.join(c, 'ya-prop.nuspec'), 'w').write('''<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2015/06/nuspec.xsd">
  <metadata>
    <id>ya-prop</id>
    <version>%s</version>
    <title>YA-PROP</title>
    <authors>Costantino Cerrotta IC8TEM</authors>
    <owners>IC8TEM</owners>
    <projectUrl>https://github.com/ic8tem/ya-prop</projectUrl>
    <licenseUrl>https://github.com/ic8tem/ya-prop/blob/main/LICENSE</licenseUrl>
    <requireLicenseAcceptance>false</requireLicenseAcceptance>
    <projectSourceUrl>https://github.com/ic8tem/ya-prop</projectSourceUrl>
    <tags>ya-prop ham-radio hf muf propagation voacap</tags>
    <summary>HF propagation maps from your station</summary>
    <description>%s</description>
  </metadata>
  <files><file src="tools\\**" target="tools" /></files>
</package>
''' % (ver, desc))
open(os.path.join(c, 'tools', 'chocolateyinstall.ps1'), 'w').write('''$ErrorActionPreference = 'Stop'
$args = @{
  packageName    = 'ya-prop'
  fileType       = 'exe'
  url64bit       = '%s%s'
  checksum64     = '%s'
  checksumType64 = 'sha256'
  silentArgs     = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
  validExitCodes = @(0)
}
Install-ChocolateyPackage @args
''' % (R, setup, sha(setup)))
print('descrizioni scritte in', out)
