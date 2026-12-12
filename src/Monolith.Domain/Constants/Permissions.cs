namespace Monolith.Domain.Constants;

/// <summary>
/// Fine-grained rights carried in the JWT <c>permission</c> claim and enforced with <c>[HasPermission(...)]</c>.
/// Convention: <c>area.action</c>, lower-case. Add one nested class per area.
/// </summary>
public static class Permissions
{
    public static class Media
    {
        public const string Upload = "media.upload";
    }
}
