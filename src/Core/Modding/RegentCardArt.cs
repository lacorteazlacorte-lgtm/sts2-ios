using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace MegaCrit.Sts2.Core.Modding;

/// <summary>
/// Loads the Regent Full Art portrait pack. The pack contains raw PNGs so it does not depend on
/// editor-generated .import/.ctex files; textures are created from the PNG bytes and cached here.
/// </summary>
public static class RegentCardArt
{
	public const string FullArtPackFileName = "RegentFullArt.pck";

	private static bool _mountAttempted;
	private static bool _fullArtMounted;
	private static readonly Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>();

	public static bool IsMounted => _fullArtMounted;
	public static string ActiveSetName => "fullart";
	public static int ActiveCount => RegentFullArtCardArtTable.Count;

	/// <summary>Mounts the baked Full Art pack. Safe to call more than once.</summary>
	public static bool Mount()
	{
		if (_mountAttempted)
		{
			return IsMounted;
		}
		_mountAttempted = true;
		string path = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", FullArtPackFileName);
		if (!Godot.FileAccess.FileExists(path))
		{
			Log.Warn("[RegentCardArt] " + FullArtPackFileName + " is not beside the executable (" + path + ")");
			return false;
		}
		_fullArtMounted = ProjectSettings.LoadResourcePack(path);
		if (!_fullArtMounted)
		{
			Log.Error("[RegentCardArt] Godot refused to mount " + path);
			return false;
		}
		Log.Info("[RegentCardArt] mounted Full Art with " + ActiveCount + " replacement portraits");
		return true;
	}

	public static bool HasReplacement(Type cardType)
	{
		return TryGetPath(cardType, out _);
	}

	/// <summary>Returns the res:// path for a card's Full Art PNG when present.</summary>
	public static bool TryGetPath(Type cardType, out string path)
	{
		path = string.Empty;
		if (!IsMounted || cardType == null)
		{
			return false;
		}
		string fullName = cardType.FullName;
		if (fullName == null || !RegentFullArtCardArtTable.TryGet(fullName, out string candidate))
		{
			return false;
		}
		if (!Godot.FileAccess.FileExists(candidate))
		{
			return false;
		}
		path = candidate;
		return true;
	}

	/// <summary>Loads and caches a Full Art PNG as an ImageTexture.</summary>
	public static bool TryGetTexture(Type cardType, out Texture2D texture)
	{
		texture = null;
		if (!TryGetPath(cardType, out string path))
		{
			return false;
		}
		if (_textureCache.TryGetValue(path, out Texture2D cached) && GodotObject.IsInstanceValid(cached))
		{
			texture = cached;
			return true;
		}
		Godot.Image image = Godot.Image.LoadFromFile(path);
		if (image == null || image.IsEmpty())
		{
			Log.Warn("[RegentCardArt] could not decode " + path);
			return false;
		}
		image.GenerateMipmaps();
		texture = ImageTexture.CreateFromImage(image);
		if (texture == null)
		{
			return false;
		}
		_textureCache[path] = texture;
		return true;
	}
}
