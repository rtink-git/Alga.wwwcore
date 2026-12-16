using System.Text.Json.Serialization;

namespace Alga.wwwcore.Helpers;

[JsonSerializable(typeof(TelegramInitDataValidator.UserData))]
internal partial class TelegramJsonContext : JsonSerializerContext { }
