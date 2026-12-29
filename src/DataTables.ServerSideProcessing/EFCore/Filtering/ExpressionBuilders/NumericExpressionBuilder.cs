using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using DataTables.ServerSideProcessing.Data.Enums;

namespace DataTables.ServerSideProcessing.EFCore.Filtering.ExpressionBuilders;

internal static class NumericExpressionBuilder
{
    internal static Expression<Func<T, bool>> Build<T, S>(PropertyInfo propertyInfo, FilterOperations filterType, S searchValue)
        where T : class where S : INumber<S>
    {
        (ParameterExpression parameter, MemberExpression memberAccess, Type propertyType) = Shared.GetPropertyExpressionParts<T>(propertyInfo);
        // Get the underlying type if it's nullable (e.g., int from int?)
        Type underlyingType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        if (!underlyingType.IsNumericType())
            throw new InvalidOperationException($"Property '{propertyInfo.Name}' is not a numeric type.");

        // Without this check the conversion below would silently change the value (e.g., 1.5 to 1 for an int property)
        if (underlyingType != typeof(S))
            throw new ArgumentException($"Property '{propertyInfo.Name}' is of type '{underlyingType.Name}', but the filter value is of type '{typeof(S).Name}'.");

        // Convert to the original property type, which can be nullable
        Expression sqlParameter = Expression.Convert(Shared.CreateSqlParameter(searchValue), propertyType);
        Expression comparison = filterType switch
        {
            FilterOperations.Equals => Expression.Equal(memberAccess, sqlParameter),
            FilterOperations.NotEqual => Expression.NotEqual(memberAccess, sqlParameter),
            FilterOperations.GreaterThan => Expression.GreaterThan(memberAccess, sqlParameter),
            FilterOperations.GreaterThanOrEqual => Expression.GreaterThanOrEqual(memberAccess, sqlParameter),
            FilterOperations.LessThan => Expression.LessThan(memberAccess, sqlParameter),
            FilterOperations.LessThanOrEqual => Expression.LessThanOrEqual(memberAccess, sqlParameter),
            _ => throw new InvalidOperationException($"Filter operation '{filterType}' is not valid for numeric filtering.")
        };
        return Expression.Lambda<Func<T, bool>>(comparison, parameter);
    }

    private static bool IsNumericType(this Type type)
    {
        return type == typeof(int) || type == typeof(double) || type == typeof(decimal) || type == typeof(float) ||
               type == typeof(long) || type == typeof(short);
    }
}
