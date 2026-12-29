using System.Linq.Expressions;
using System.Reflection;
using DataTables.ServerSideProcessing.Data.Enums;
using DataTables.ServerSideProcessing.EFCore.ReflectionCache;
using Microsoft.EntityFrameworkCore;

namespace DataTables.ServerSideProcessing.EFCore.Filtering.ExpressionBuilders;

internal static class TextExpressionBuilder
{
    internal static Expression<Func<T, bool>> Build<T>(PropertyInfo propertyInfo, FilterOperations filterType, string searchValue) where T : class
    {
        (ParameterExpression parameter, MemberExpression memberAccess, Type propertyType) = Shared.GetPropertyExpressionParts<T>(propertyInfo);
        // Get the underlying type if it's nullable (e.g., string from string?)
        Type underlyingType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        if (underlyingType != typeof(string)) throw new InvalidOperationException($"Property '{propertyInfo.Name}' is not a string type.");

        Expression sqlParameter = Shared.CreateSqlParameter(searchValue);
        Expression comparison = filterType switch
        {
            FilterOperations.Equals => Expression.Equal(memberAccess, sqlParameter),
            FilterOperations.NotEqual => Expression.NotEqual(memberAccess, sqlParameter),
            FilterOperations.Contains => Expression.Call(memberAccess, MethodInfoCache.s_stringContains, sqlParameter),
            // NULL doesn't contain the value either, but NOT LIKE skips NULL rows in SQL, so they are included explicitly
            FilterOperations.DoesNotContain => Expression.OrElse(Expression.Equal(memberAccess, Expression.Constant(null, typeof(string))),
                                                                 Expression.Not(Expression.Call(memberAccess, MethodInfoCache.s_stringContains, sqlParameter))),
            FilterOperations.StartsWith => Expression.Call(typeof(DbFunctionsExtensions),
                                                           nameof(DbFunctionsExtensions.Like), Type.EmptyTypes,
                                                           Expression.Constant(EF.Functions), memberAccess,
                                                           Shared.CreateSqlParameter($"{searchValue}%")),
            FilterOperations.EndsWith => Expression.Call(typeof(DbFunctionsExtensions),
                                                         nameof(DbFunctionsExtensions.Like), Type.EmptyTypes,
                                                         Expression.Constant(EF.Functions), memberAccess,
                                                         Shared.CreateSqlParameter($"%{searchValue}")),
            _ => throw new InvalidOperationException($"Filter operation '{filterType}' is not valid for text filtering."),
        };

        return Expression.Lambda<Func<T, bool>>(comparison, parameter);
    }
}
