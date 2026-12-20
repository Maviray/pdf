namespace Maviray.Pdf;

/// <summary>
/// Registers an installed family by its name: every face that a <see cref="FontCatalog"/> lists for it (spec SF-04).
/// </summary>
public static class SystemFontRegistration
{
    /// <summary>
    /// Registers every face that <see cref="FontCatalog.Installed"/> lists for <paramref name="family"/>, under the
    /// family's name as the catalog spells it, with each face's index, weight and style, in the catalog's order. Every
    /// face is loaded before any is registered, so a face that can't load registers none of the family.
    /// </summary>
    /// <param name="registry">The registry, such as <see cref="FontRegistry.Default"/>.</param>
    /// <param name="family">The family's name. Families compare by ordinal, ignoring case.</param>
    /// <returns>The registry.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> or <paramref name="family"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, the catalog lists no face of it, or the
    /// registry has a face of the family with the weight and style of one of its faces; the faces registered before
    /// that one stay registered.</exception>
    /// <exception cref="InvalidDataException">A face is damaged. The message names the face and its file.</exception>
    /// <exception cref="NotSupportedException">A face is one the library can't embed correctly. The message names the
    /// face and its file.</exception>
    /// <exception cref="IOException">A font file can't be read, such as when it was deleted after the search; or it has
    /// changed since the search, and has no face the catalog lists, which the message names with the file.</exception>
    /// <exception cref="UnauthorizedAccessException">A font file may not be read.</exception>
    public static FontRegistry RegisterSystemFamily(this FontRegistry registry, string family)
    {
        Check(registry, family);
        return RegisterSystemFamily(registry, family, FontCatalog.Installed);
    }

    /// <summary>
    /// Registers every face that <paramref name="catalog"/> lists for <paramref name="family"/>, under the family's
    /// name as the catalog spells it, with each face's index, weight and style, in the catalog's order. Every face is
    /// loaded before any is registered, so a face that can't load registers none of the family.
    /// </summary>
    /// <param name="registry">The registry, such as <see cref="FontRegistry.Default"/>.</param>
    /// <param name="family">The family's name. Families compare by ordinal, ignoring case.</param>
    /// <param name="catalog">The catalog, such as one from <see cref="FontCatalog.Scan(IEnumerable{string})"/>.</param>
    /// <returns>The registry.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/>, <paramref name="family"/> or
    /// <paramref name="catalog"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, the catalog lists no face of it, or the
    /// registry has a face of the family with the weight and style of one of its faces; the faces registered before
    /// that one stay registered.</exception>
    /// <exception cref="InvalidDataException">A face is damaged. The message names the face and its file.</exception>
    /// <exception cref="NotSupportedException">A face is one the library can't embed correctly. The message names the
    /// face and its file.</exception>
    /// <exception cref="IOException">A font file can't be read, such as when it was deleted after the search; or it has
    /// changed since the search, and has no face the catalog lists, which the message names with the file.</exception>
    /// <exception cref="UnauthorizedAccessException">A font file may not be read.</exception>
    public static FontRegistry RegisterSystemFamily(this FontRegistry registry, string family, FontCatalog catalog)
    {
        Check(registry, family);
        ArgumentNullException.ThrowIfNull(catalog);
        if (!Register(registry, family, catalog))
        {
            throw new ArgumentException(
                catalog.SkippedFamilies.Contains(family)
                    ? $"The family '{family}' is installed, but the catalog skipped each of its faces: FontCatalog.Skipped gives the reasons."
                    : $"The family '{family}' isn't installed: the catalog lists no face of it.",
                nameof(family));
        }

        return registry;
    }

    /// <summary>
    /// Registers <paramref name="family"/> as <see cref="RegisterSystemFamily(FontRegistry, string)"/> does, or returns
    /// false when <see cref="FontCatalog.Installed"/> lists no face of it. Every other failure throws as there.
    /// </summary>
    /// <param name="registry">The registry, such as <see cref="FontRegistry.Default"/>.</param>
    /// <param name="family">The family's name. Families compare by ordinal, ignoring case.</param>
    /// <returns>True when the family was registered, and false when the catalog lists no face of it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> or <paramref name="family"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, or the registry has a face of the family
    /// with the weight and style of one of its faces.</exception>
    /// <exception cref="InvalidDataException">A face is damaged.</exception>
    /// <exception cref="NotSupportedException">A face is one the library can't embed correctly.</exception>
    /// <exception cref="IOException">A font file can't be read, or has changed since the search, and has no face the
    /// catalog lists.</exception>
    /// <exception cref="UnauthorizedAccessException">A font file may not be read.</exception>
    public static bool TryRegisterSystemFamily(this FontRegistry registry, string family)
    {
        Check(registry, family);
        return TryRegisterSystemFamily(registry, family, FontCatalog.Installed);
    }

    /// <summary>
    /// Registers <paramref name="family"/> as <see cref="RegisterSystemFamily(FontRegistry, string, FontCatalog)"/>
    /// does, or returns false when <paramref name="catalog"/> lists no face of it. Every other failure throws as there.
    /// </summary>
    /// <param name="registry">The registry, such as <see cref="FontRegistry.Default"/>.</param>
    /// <param name="family">The family's name. Families compare by ordinal, ignoring case.</param>
    /// <param name="catalog">The catalog, such as one from <see cref="FontCatalog.Scan(IEnumerable{string})"/>.</param>
    /// <returns>True when the family was registered, and false when the catalog lists no face of it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/>, <paramref name="family"/> or
    /// <paramref name="catalog"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, or the registry has a face of the family
    /// with the weight and style of one of its faces.</exception>
    /// <exception cref="InvalidDataException">A face is damaged.</exception>
    /// <exception cref="NotSupportedException">A face is one the library can't embed correctly.</exception>
    /// <exception cref="IOException">A font file can't be read, or has changed since the search, and has no face the
    /// catalog lists.</exception>
    /// <exception cref="UnauthorizedAccessException">A font file may not be read.</exception>
    public static bool TryRegisterSystemFamily(this FontRegistry registry, string family, FontCatalog catalog)
    {
        Check(registry, family);
        ArgumentNullException.ThrowIfNull(catalog);
        return Register(registry, family, catalog);
    }

    // Checked before anything else, so a bad call never searches the installed fonts.
    private static void Check(FontRegistry registry, string family)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
    }

    // False when the catalog lists no face of the family. Each file is read once, and every face is loaded into a
    // registry of its own first, so a face that can't load throws before any is registered; then the faces are
    // registered from the same bytes.
    private static bool Register(FontRegistry registry, string family, FontCatalog catalog)
    {
        var faces = catalog.Faces.Where(face => string.Equals(face.Family, family, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (faces.Length == 0)
        {
            return false;
        }

        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var loading = new FontRegistry();
        foreach (var face in faces)
        {
            if (!files.TryGetValue(face.Path, out var data))
            {
                data = File.ReadAllBytes(face.Path);
                files.Add(face.Path, data);
            }

            try
            {
                loading.Register(face.Family, data, face.Index, face.Weight, face.Italic);
            }
            catch (InvalidDataException exception)
            {
                throw new InvalidDataException(Naming(face, exception), exception);
            }
            catch (NotSupportedException exception)
            {
                throw new NotSupportedException(Naming(face, exception), exception);
            }
            catch (ArgumentOutOfRangeException exception)
            {
                // The file has fewer faces than when the catalog was made.
                throw new IOException(
                    $"Face {face.Index} of {face.Path}: the file has changed since the search, and has no such face now.", exception);
            }
        }

        foreach (var face in faces)
        {
            registry.Register(face.Family, files[face.Path], face.Index, face.Weight, face.Italic);
        }

        return true;
    }

    private static string Naming(FontCatalogFace face, Exception exception) =>
        $"Face {face.Index} of {face.Path}: {exception.Message}";
}
