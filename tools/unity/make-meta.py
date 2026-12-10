"""Writes Unity .meta files for every file and folder of a Unity package that lacks one.
GUIDs are derived from the package name and path, so they are stable across machines and re-syncs.

    python3 tools/unity/make-meta.py                  # the Strand package
    python3 tools/unity/make-meta.py <package folder>  # any package, such as a module
"""
import hashlib
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PKG_NAME = "com.helixstudios.strand"
PKG = os.path.join(ROOT, "engines", "unity", PKG_NAME)
if len(sys.argv) > 1:
    PKG = os.path.abspath(sys.argv[1])
    with open(os.path.join(PKG, "package.json"), encoding="utf-8") as f:
        PKG_NAME = json.load(f)["name"]

TAIL = "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
IMPORTERS = {
    ".cs": "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    ".asmdef": "AssemblyDefinitionImporter:\n" + TAIL,
    ".md": "TextScriptImporter:\n" + TAIL,
    ".txt": "TextScriptImporter:\n" + TAIL,
    ".json": "TextScriptImporter:\n" + TAIL,
    ".png": """TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 2
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""",
}
FOLDER = "folderAsset: yes\nDefaultImporter:\n" + TAIL
DEFAULT = "DefaultImporter:\n" + TAIL


def guid(rel):
    return hashlib.md5((PKG_NAME + "/" + rel.replace(os.sep, "/")).encode("utf-8")).hexdigest()


def hidden(name):
    return name.startswith(".") or name.endswith("~")


def write_meta(path, body):
    meta = path + ".meta"
    if os.path.exists(meta):
        return 0
    rel = os.path.relpath(path, PKG)
    with open(meta, "w", encoding="utf-8", newline="\n") as f:
        f.write(f"fileFormatVersion: 2\nguid: {guid(rel)}\n{body}")
    return 1


created = 0
for dirpath, dirnames, filenames in os.walk(PKG):
    dirnames[:] = sorted(d for d in dirnames if not hidden(d))
    for d in dirnames:
        created += write_meta(os.path.join(dirpath, d), FOLDER)
    for name in sorted(filenames):
        if hidden(name) or name.endswith(".meta"):
            continue
        path = os.path.join(dirpath, name)
        ext = os.path.splitext(name)[1]
        body = "PackageManifestImporter:\n" + TAIL if name == "package.json" and dirpath == PKG else IMPORTERS.get(ext, DEFAULT)
        created += write_meta(path, body)

# Remove metas whose asset no longer exists.
removed = 0
for dirpath, dirnames, filenames in os.walk(PKG):
    dirnames[:] = [d for d in dirnames if not hidden(d)]
    for name in filenames:
        if name.endswith(".meta") and not os.path.exists(os.path.join(dirpath, name[:-5])):
            os.remove(os.path.join(dirpath, name))
            removed += 1
print(f"created {created} meta files, removed {removed}")
