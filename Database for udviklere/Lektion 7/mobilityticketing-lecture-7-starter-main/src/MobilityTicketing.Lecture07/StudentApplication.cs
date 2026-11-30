using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Eventing.Reader;
using System.Runtime.Intrinsics.X86;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
using Microsoft.VisualBasic;
using MobilityTicketing.Lecture07.Contracts;
using MobilityTicketing.Lecture07.Data;
using MobilityTicketing.Lecture07.Diagnostics;

namespace MobilityTicketing.Lecture07;

public sealed class StudentApplication(
    string connection,
    TimeProvider? clock = null,
    ApplicationHooks? hooks = null,
    RunMeasurement? measurement = null) : ILectureApplication
{
    public string Connection { get; } = connection;
    public TimeProvider Clock { get; } = clock ?? TimeProvider.System;
    public ApplicationHooks Hooks { get; } = hooks ?? new ApplicationHooks();
    public RunMeasurement Measurement { get; } = measurement ?? new RunMeasurement();

    private static bool IsTransientConcurrencyException(Exception ex)
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            var sqlState = current.GetType()
                .GetProperty("SqlState")?
                .GetValue(current) as string;

            if (sqlState is "40001" or "40P01")
                return true;
        }

        return false;
    }
    // Connect your command and query classes here.
    public async Task<List<RouteOverviewDto>> ReadOverviewAsync(
    TimeWindow window,
    CancellationToken ct = default)
    {
        if (window.FromUtc > window.ToUtc)
            throw new ArgumentException("The start of the time window must not be after its end.");

        using var db = CreateContext();

        return await db.Routes
            .OrderBy(r => r.Id)
            .Select(r => new RouteOverviewDto(
                r.Id,
                r.Name,
                r.Trips.Count(t =>
                    t.Status != "Cancelled" &&
                    t.DepartureUtc >= window.FromUtc &&
                    t.DepartureUtc < window.ToUtc),
                r.Trips
                    .Where(t =>
                        t.Status != "Cancelled" &&
                        t.DepartureUtc >= window.FromUtc &&
                        t.DepartureUtc < window.ToUtc)
                    .OrderBy(t => t.DepartureUtc)
                    .Select(t => (DateTime?)t.DepartureUtc)
                    .FirstOrDefault()
            ))
            .ToListAsync(ct);
    }

    public async Task<CancelResult> CancelTripAsync(
    string tripId,
    CancellationToken ct = default)
    {

        if (string.IsNullOrWhiteSpace(tripId))
            throw new ArgumentException("Trip ID cannot be empty.", nameof(tripId));

        const int maxAttempts = 5;

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            await using var db = CreateContext();

            await using var transaction = await db.Database
                .BeginTransactionAsync(
                    System.Data.IsolationLevel.ReadCommitted, ct);

            try
            {
                var locked = await db.Trips
                    .Where(t => t.Id == tripId)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(
                            t => t.Status,
                            t => t.Status),
                        ct);

                if (locked == 0)
                    return CancelResult.NotFound;

                var trip = await db.Trips
                    .FirstAsync(t => t.Id == tripId, ct);

                if (trip.Status == "Cancelled")
                    return CancelResult.AlreadyCancelled;

                trip.Status = "Cancelled";

                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                return CancelResult.Cancelled;
            }
            catch (Exception ex) when (
                IsTransientConcurrencyException(ex) &&
                attempt < maxAttempts - 1)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                await Task.Delay(
                    TimeSpan.FromMilliseconds(10 * (attempt + 1)),
                    ct);
            }
        }

        throw new InvalidOperationException(
            "Cancellation could not be completed after multiple attempts.");
    }

    public async Task<RenameResult> RenameRouteAsync(
    string routeId,
    string name,
    CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(routeId))
            throw new ArgumentException("Route ID cannot be empty.", nameof(routeId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Route name cannot be empty.", nameof(name));

        using var db = CreateContext();

        var route = await db.Routes.FindAsync([routeId], ct);

        if (route == null)
            return RenameResult.NotFound;

        route.Name = name.Trim();

        await db.SaveChangesAsync(ct);

        return RenameResult.Renamed;
    }

    public async Task<BookingResult> BookTripAsync(
    string tripId,
    string requestId,
    CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(requestId))
            throw new ArgumentException(
                "Request ID cannot be empty.",
                nameof(requestId));

        if (string.IsNullOrWhiteSpace(tripId))
            return new BookingResult(BookingStatus.NotFound);

        const int maxAttempts = 5;

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            await using var db = CreateContext();

            await using var transaction = await db.Database
                .BeginTransactionAsync(
                    System.Data.IsolationLevel.ReadCommitted, ct);

            try
            {
                // Acquire a write lock on the trip row.
                var locked = await db.Trips
                    .Where(t => t.Id == tripId)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(
                            t => t.Status,
                            t => t.Status),
                        ct);

                if (locked == 0)
                    return new BookingResult(BookingStatus.NotFound);

                // Reload the trip after acquiring the lock.
                var trip = await db.Trips
                    .FirstAsync(t => t.Id == tripId, ct);

                // Idempotency check.
                var existing = await db.Bookings
                    .FindAsync(new object[] { requestId }, ct);

                if (existing != null)
                {
                    await transaction.CommitAsync(ct);

                    if (existing.TripId != tripId)
                        return new BookingResult(
                            BookingStatus.RequestConflict);

                    return new BookingResult(
                        BookingStatus.AlreadyBooked,
                        new BookingReceipt(
                            existing.RequestId,
                            existing.TripId,
                            existing.BookedAtUtc));
                }

                if (trip.Status == "Cancelled")
                    return new BookingResult(BookingStatus.Cancelled);

                var bookingTime = Clock.GetUtcNow().UtcDateTime;

                if (bookingTime > trip.DepartureUtc)
                    return new BookingResult(BookingStatus.NotFound);

                var booking = new Booking
                {
                    RequestId = requestId,
                    TripId = tripId,
                    BookedAtUtc = bookingTime
                };

                db.Bookings.Add(booking);

                await db.SaveChangesAsync(ct);

                // Use the persisted timestamp in the receipt.
                await db.Entry(booking).ReloadAsync(ct);

                var receipt = new BookingReceipt(
                    booking.RequestId,
                    booking.TripId,
                    booking.BookedAtUtc);

                await transaction.CommitAsync(ct);

                return new BookingResult(
                    BookingStatus.Booked,
                    receipt);
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                // Check whether another request inserted the same ID.
                await using var retryDb = CreateContext();

                var existing = await retryDb.Bookings
                    .FindAsync(new object[] { requestId }, ct);

                if (existing != null)
                {
                    if (existing.TripId != tripId)
                        return new BookingResult(
                            BookingStatus.RequestConflict);

                    return new BookingResult(
                        BookingStatus.AlreadyBooked,
                        new BookingReceipt(
                            existing.RequestId,
                            existing.TripId,
                            existing.BookedAtUtc));
                }

                throw;
            }
            catch (Exception ex) when (
            IsTransientConcurrencyException(ex) &&
            attempt < maxAttempts - 1)
            {
                await transaction.RollbackAsync(CancellationToken.None);

                // Retry using a completely new DbContext.
                await Task.Delay(
                    TimeSpan.FromMilliseconds(10 * (attempt + 1)),
                    ct);
            }
        }

        throw new InvalidOperationException(
            "Booking could not be completed after multiple attempts.");
    }

    public async Task<PublishResult> PublishSnapshotAsync(string snapshotId, TimeWindow window,
        CancellationToken ct = default)
    {
        DatabaseSession.RequireText(snapshotId, nameof(snapshotId));
        window.Validate();
        return await DatabaseSession.WriteAsync(Connection, "snapshot:" + snapshotId, async db =>
        {
            var routes = new List<RouteOverviewDto>();
            var existing = await db.Set<SnapshotBoard>().FindAsync([snapshotId], ct);
            if (existing is not null)
            {
                if (existing.FromtUtc != window.FromUtc || existing.ToUtc != window.ToUtc)
                    throw new SnapshotConflictException(snapshotId);
                routes = await Queries.LazyRouteOverviewQuery.ExecuteAsync(db, existing.FromtUtc, existing.ToUtc, ct);
                return PublishResult.AlreadyPublished;
            }

            var publishTime = Clock.GetUtcNow().UtcDateTime;
            publishTime = new DateTime(publishTime.Ticks - publishTime.Ticks % 10, DateTimeKind.Utc);
            var snapshot = new PublishedSnapshot(snapshotId, window, publishTime, routes);
            db.Set<SnapshotBoard>().Add(new SnapshotBoard
            {
                Id = snapshotId,
                FromtUtc = window.FromUtc,
                ToUtc = window.ToUtc,
                snapshotData = JsonSerializer.Serialize(snapshot)
            });
            return PublishResult.Published;
        }, ct, Hooks.BeforePublishCommit);
    }

    public async Task<PublishedSnapshot> ReadSnapshotAsync(string snapshotId, CancellationToken ct = default)
    {
        using var db = CreateContext();

        var snapshot = await db.Set<SnapshotBoard>().AsNoTracking()
        .Where(snapshot => snapshot.Id == snapshotId)
        .Select(snapshot => snapshot.snapshotData)
        .SingleOrDefaultAsync();

        if (snapshot == null)
            throw new SnapshotNotFoundException(snapshotId);

        return JsonSerializer.Deserialize<PublishedSnapshot>(snapshot) ?? throw new SnapshotNotFoundException(snapshotId);
    }    

    public LectureDbContext CreateContext()
    {
        return LectureDbContext.Create(Connection, measurement: Measurement);
    }
}