namespace TaskManagement.Application.Common;

/// <summary>
/// One page of a longer list.
/// </summary>
/// <typeparam name="T">Type of the items.</typeparam>
/// <param name="Items">Items on this page.</param>
/// <param name="Page">Page number, starting at 1.</param>
/// <param name="PageSize">Maximum number of items per page.</param>
/// <param name="TotalCount">Number of items on all pages.</param>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long TotalCount);
