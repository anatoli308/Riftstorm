using System.Threading.Tasks;

namespace Riftstorm.Management.SoundManagement
{
    /// <summary>Loader-Plugin fuer den <see cref="SoundRegistry"/>.</summary>
    public interface ISoundLoader
    {
        /// <summary>True, wenn dieser Loader den angegebenen Key bedienen kann.</summary>
        bool CanLoad(string key);

        /// <summary>Laedt den Clip und liefert den aktualisierten Eintrag oder <c>null</c>.</summary>
        Task<SoundData> LoadAsync(string key);
    }
}
