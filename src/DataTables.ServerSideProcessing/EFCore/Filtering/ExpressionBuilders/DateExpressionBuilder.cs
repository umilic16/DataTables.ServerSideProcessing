using System.Linq.Expressions;
using System.Reflection;
using DataTables.ServerSideProcessing.Data.Enums;

namespace DataTables.ServerSideProcessing.EFCore.Filtering.ExpressionBuilders;

internal static class DateExpressionBuilder
{
    internal static Expression<Func<T, bool>> Build<T>(PropertyInfo propertyInfo, FilterOperations filterType, DateOnly searchValue) where T : class
    {
        (ParameterExpression parameter, MemberExpression memberAccess, Type propertyType) = Shared.GetPropertyExpressionParts<T>(propertyInfo);
        // Get the underlying type if it's nullable (e.g., int from int?)
        Type underlyingType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        if (underlyingType != typeof(DateTime) && underlyingType != typeof(DateOnly) && underlyingType != typeof(DateTimeOffset))
            throw new InvalidOperationException($"Property '{propertyInfo.Name}' is not a DateTime/DateOnly type.");

        Expression comparison;
        if (underlyingType == typeof(DateOnly))
        {
            Expression sqlParameter = Expression.Convert(Shared.CreateSqlParameter(searchValue), propertyType);

            comparison = filterType switch
            {
                FilterOperations.Equals => Expression.Equal(memberAccess, sqlParameter),
                FilterOperations.NotEqual => Expression.NotEqual(memberAccess, sqlParameter),
                FilterOperations.GreaterThan => Expression.GreaterThan(memberAccess, sqlParameter),
                FilterOperations.GreaterThanOrEqual => Expression.GreaterThanOrEqual(memberAccess, sqlParameter),
                FilterOperations.LessThan => Expression.LessThan(memberAccess, sqlParameter),
                FilterOperations.LessThanOrEqual => Expression.LessThanOrEqual(memberAccess, sqlParameter),
                _ => throw new InvalidOperationException($"Filter operation '{filterType}' is not valid for date filtering.")
            };
        }
        else
        {
            // For DateTime or DateTimeOffset, create values with time component set to start of the day and start of the next day (exclusive end)
            Expression dateTimeBase;
            Expression dateTimeEnd;
            if (underlyingType == typeof(DateTimeOffset))
            {
                dateTimeBase = Shared.CreateSqlParameter(new DateTimeOffset(searchValue.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
                dateTimeEnd = Shared.CreateSqlParameter(new DateTimeOffset(searchValue.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
            }
            else
            {
                // DateTime
                dateTimeBase = Shared.CreateSqlParameter(searchValue.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
                dateTimeEnd = Shared.CreateSqlParameter(searchValue.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
            }
            dateTimeBase = Expression.Convert(dateTimeBase, propertyType);
            dateTimeEnd = Expression.Convert(dateTimeEnd, propertyType);

            comparison = filterType switch
            {
                FilterOperations.Equals =>
                    Expression.AndAlso(
                        Expression.GreaterThanOrEqual(memberAccess, dateTimeBase),
                        Expression.LessThan(memberAccess, dateTimeEnd)
                    ),
                FilterOperations.NotEqual =>
                    Expression.OrElse(
                        Expression.LessThan(memberAccess, dateTimeBase),
                        Expression.GreaterThanOrEqual(memberAccess, dateTimeEnd)
                    ),
                FilterOperations.GreaterThan => Expression.GreaterThanOrEqual(memberAccess, dateTimeEnd),
                FilterOperations.GreaterThanOrEqual => Expression.GreaterThanOrEqual(memberAccess, dateTimeBase),
                FilterOperations.LessThan => Expression.LessThan(memberAccess, dateTimeBase),
                FilterOperations.LessThanOrEqual => Expression.LessThan(memberAccess, dateTimeEnd),
                _ => throw new InvalidOperationException($"Filter operation '{filterType}' is not valid for date filtering.")
            };

            if (filterType == FilterOperations.NotEqual && underlyingType != propertyType)
                comparison = Expression.OrElse(Expression.Equal(memberAccess, Expression.Constant(null, propertyType)), comparison);
        }
        return Expression.Lambda<Func<T, bool>>(comparison, parameter);
    }
}
