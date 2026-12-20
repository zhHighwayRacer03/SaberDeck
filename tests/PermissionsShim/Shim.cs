namespace System.Security
{
    public abstract class CodeAccessPermission
    {
        public void Demand() => throw new SecurityException("Code access security is not supported (test shim).");
    }
}

namespace System.Security.Permissions
{
    [Flags] public enum ReflectionPermissionFlag { NoFlags = 0, TypeInformation = 1, MemberAccess = 2, ReflectionEmit = 4, RestrictedMemberAccess = 8, AllFlags = 7 }

    public sealed class ReflectionPermission : CodeAccessPermission
    {
        public ReflectionPermission(ReflectionPermissionFlag flag) { }
        public ReflectionPermission(PermissionState state) { }
    }

    public sealed class SecurityPermission : CodeAccessPermission
    {
        public SecurityPermission(SecurityPermissionFlag flag) { }
        public SecurityPermission(PermissionState state) { }
    }
}
