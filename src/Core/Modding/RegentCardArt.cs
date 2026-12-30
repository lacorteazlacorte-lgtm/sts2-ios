using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace MegaCrit.Sts2.Core.Modding;

/// <summary>
/// Selects optional Regent card portraits through RegentArt.txt beside the executable.
/// Missing/invalid selector keeps the game's original portraits.
/// </summary>
public static class RegentCardArt
{
	public const string SelectorFileName = "RegentArt.txt";
	private static bool _mountAttempted;
	private static string _activeSetName = "original";
	private static bool _activeSetMounted;
	private static readonly Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>();

	public static bool IsMounted => _activeSetMounted;
	public static string ActiveSetName => _activeSetName;
	public static int ActiveCount => _activeSetName switch
	{
		"anime" => RegentCardArtTable.Count,
		"fem" => RegentFemCardArtTable.Count,
		"fullart" => RegentFullArtCardArtTable.Count,
		_ => 0
	};

	/// <summary>Reads the optional selector and mounts only the selected Regent art pack.</summary>
	public static bool Mount()
	{
		if (_mountAttempted)
		{
			return _activeSetMounted;
		}
		_mountAttempted = true;
		// iOS app bundles are signed/read-only after installation. Read the selector
		// from the app's shared Documents folder so it can be edited in the Files app.
		string documentsDirectory = OS.GetSystemDir(OS.SystemDir.Documents);
		string selectorPath = Path.Combine(documentsDirectory, SelectorFileName);
		if (!Godot.FileAccess.FileExists(selectorPath))
		{
			// Keep compatibility with desktop builds and manually modified app bundles.
			string executableDirectory = Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".";
			selectorPath = Path.Combine(executableDirectory, SelectorFileName);
		}
		if (!Godot.FileAccess.FileExists(selectorPath))
		{
			Log.Info("[RegentCardArt] no selector found; using original Regent portraits");
			return false;
		}
		string selected;
		try
		{
			selected = Godot.FileAccess.GetFileAsString(selectorPath).Trim().ToLowerInvariant();
		}
		catch (Exception ex)
		{
			Log.Warn("[RegentCardArt] could not read selector: " + ex.Message);
			return false;
		}
		if (selected != "anime" && selected != "fem" && selected != "fullart")
		{
			Log.Warn("[RegentCardArt] unknown selector '" + selected + "'; using original Regent portraits");
			return false;
		}
		string packName = selected switch
		{
			"anime" => "RegentArt.pck",
			"fem" => "RegentFemArt.pck",
			_ => "RegentFullArt.pck"
		};
		// Art packs are bundled beside the app executable, not in Documents.
		string directory = Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".";
		string packPath = Path.Combine(directory, packName);
		if (!Godot.FileAccess.FileExists(packPath))
		{
			Log.Warn("[RegentCardArt] selected pack is missing: " + packPath);
			return false;
		}
		// The replacement PCK deliberately reuses the game's res:// paths. Allow it to override the base PCK.
		if (!ProjectSettings.LoadResourcePack(packPath, replaceFiles: true))
		{
			Log.Error("[RegentCardArt] Godot refused to mount " + packPath);
			return false;
		}
		_activeSetName = selected;
		_activeSetMounted = true;
		Log.Info("[RegentCardArt] mounted " + selected + " Regent art (" + ActiveCount + " mapped portraits)");
		return true;
	}

	public static bool HasReplacement(Type cardType) => TryGetPath(cardType, out _);

	public static bool TryGetPath(Type cardType, out string path)
	{
		path = string.Empty;
		if (!_activeSetMounted || cardType == null)
		{
			return false;
		}
		string fullName = cardType.FullName;
		if (fullName == null)
		{
			return false;
		}
		bool found = _activeSetName switch
		{
			"anime" => RegentCardArtTable.TryGet(fullName, out path),
			"fem" => RegentFemCardArtTable.TryGet(fullName, out path),
			"fullart" => RegentFullArtCardArtTable.TryGet(fullName, out path),
			_ => false
		};
		return found && Godot.FileAccess.FileExists(path);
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
		// The replacement paths are Godot resource paths (res://...), not native
		// filesystem paths. Image.LoadFromFile cannot resolve res:// inside a PCK.
		// Load the Texture2D through ResourceLoader after the selected pack is mounted.
		texture = ResourceLoader.Load<Texture2D>(path);
		if (texture == null || !GodotObject.IsInstanceValid(texture))
		{
			Log.Warn("[RegentCardArt] could not load replacement texture: " + path);
			return false;
		}
		_textureCache[path] = texture;
		return true;
	}
}