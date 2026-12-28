using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ardalis.SmartEnum;

namespace SuperAbp.Exam.Options;

/// <summary>
/// Converts SmartEnum definitions into integer-keyed option dictionaries.
/// </summary>
public static class SmartEnumOptionHelper
{
    public static Task<Dictionary<int, string>> ToDictionaryTask<TEnum>()
        where TEnum : SmartEnum<TEnum>
    {
        return Task.FromResult(SmartEnum<TEnum>.List
            .ToDictionary(item => item.Value, item => item.Name));
    }
}
