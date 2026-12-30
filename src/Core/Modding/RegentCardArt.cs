using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace MegaCrit.Sts2.Core.Modding;

/// <summary>
/// Selects original or Full Art Regent portraits using user://regent_art.txt.
/// Missing or invalid selection safely keeps the original game portraits.
/// </summary>
public static class RegentCardArt
{
	public const string SelectorFileName = "regent_art.txt";
	private const string FullArtPackFileName = "RegentFullArt.pck";
	private static bool _mountAttempted;
	private static bool _activeSetMounted;
	private static string _activeSetName = "original";
	private static readonly Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>();

	public static bool IsMounted => _activeSetMounted;
	public static string ActiveSetName => _activeSetName;
	public static int ActiveCount => _activeSetName == "fullart" ? RegentFullArtCardArtTable.Count : 0;

	/// <summary>Reads user://regent_art.txt and mounts only the selected optional pack.</summary>
	public static bool Mount()
	{
		if (_mountAttempted)
		{
			return _activeSetMounted;
		}
		_mountAttempted = true;

		string selectorPath = "user://" + SelectorFileName;
		if (!Godot.FileAccess.FileExists(selectorPath))
		{
			Log.Info("[RegentCardArt] no user:// selector found; using original Regent portraits");
			return false;
		}

		string selected;
		try
		{
			selected = Godot.FileAccess.GetFileAsString(selectorPath).Trim().ToLowerInvariant();
		}
		catch (Exception ex)
		{
			Log.Warn("[RegentCardArt] could not read " + selectorPath + ": " + ex.Message);
			return false;
		}

		if (selected == "original" || string.IsNullOrWhiteSpace(selected))
		{
			_activeSetName = "original";
			Log.Info("[RegentCardArt] original Regent portraits selected");
			return false;
		}
		if (selected != "fullart")
		{
			Log.Warn("[RegentCardArt] unknown selector '" + selected + "'; expected original or fullart");
			return false;
		}

		string directory = Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".";
		string packPath = Path.Combine(directory, FullArtPackFileName);
		if (!Godot.FileAccess.FileExists(packPath))
		{
			Log.Warn("[RegentCardArt] Full Art pack is missing: " + packPath);
			return false;
		}
		if (!ProjectSettings.LoadResourcePack(packPath, replaceFiles: true))
		{
			Log.Error("[RegentCardArt] Godot refused to mount " + packPath);
			return false;
		}

		_activeSetName = "fullart";
		_activeSetMounted = true;
		Log.Info("[RegentCardArt] mounted Full Art (" + ActiveCount + " mapped portraits)");
		return true;
	}

	public static bool HasReplacement(Type cardType) => TryGetPath(cardType, out _);

	public static bool TryGetPath(Type cardType, out string path)
	{
		path = string.Empty;
		if (!_activeSetMounted || cardType == null || cardType.FullName == null)
		{
			return false;
		}
		if (!RegentFullArtCardArtTable.TryGet(cardType.FullName, out string candidate))
		{
			return false;
		}
		if (!ResourceLoader.Exists(candidate))
		{
			return false;
		}
		path = candidate;
		return true;
	}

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
		texture = ResourceLoader.Load<Texture2D>(path);
		if (texture == null || !GodotObject.IsInstanceValid(texture))
		{
			Log.Warn("[RegentCardArt] could not load Full Art texture: " + path);
			return false;
		}
		_textureCache[path] = texture;
		return true;
	}
}