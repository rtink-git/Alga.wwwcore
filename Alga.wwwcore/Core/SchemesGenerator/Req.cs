namespace Alga.wwwcore.Core.SchemesGenerator;
readonly record struct Req(bool IsDebug, string DirectoryPath, string Version, string? ScopeSegment = null);