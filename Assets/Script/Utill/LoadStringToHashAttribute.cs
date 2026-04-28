using System;

namespace GameFramework
{
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public sealed class LoadStringToHashAttribute : Attribute
    {
        public bool _allowNumericFallback { get; }
        public string _aliase { get; }

        public LoadStringToHashAttribute()
            : this(true, Array.Empty<string>())
        {
        }

        public LoadStringToHashAttribute(params string[] aliases)
            : this(true, aliases)
        {
        }

        public LoadStringToHashAttribute(bool allowNumericFallback, params string[] aliases)
        {
            _allowNumericFallback = allowNumericFallback;
            _aliase = (aliases == null || aliases.Length == 0) ? string.Empty : aliases[0];
        }
    }
}
