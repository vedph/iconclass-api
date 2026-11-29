using Fusi.Api.DataServices;

namespace Iconclass.Api.Controllers;

/// <summary>
/// The status of the Iconclass data service, shared by its initialization
/// service, its controller and its health check (named <c>iconclass</c>).
/// Its state is a <see cref="DataServiceState"/>, whose values are the same
/// as those of the former <c>IconclassState</c>.
/// </summary>
public sealed class IconclassStatus : DataServiceStatus
{
    /// <summary>
    /// The data service name.
    /// </summary>
    public const string NAME = "Iconclass";

    /// <summary>
    /// Initializes a new instance of the <see cref="IconclassStatus"/> class.
    /// </summary>
    public IconclassStatus() : base(NAME)
    {
    }
}
