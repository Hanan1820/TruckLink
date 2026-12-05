
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace TruckLink.Support.Auth;





public abstract class Authenticatable
{
    
    [NotMapped, JsonIgnore]
    public abstract int AuthIdentifier { get; }

    
    [NotMapped, JsonIgnore]
    public abstract string AuthPassword { get; }

    
    [NotMapped, JsonIgnore]
    public abstract string Guard { get; }
}
