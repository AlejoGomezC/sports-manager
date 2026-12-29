using System.Buffers.Binary;
using Sports.Core.Members;
using Sports.Infrastructure.Members;

namespace Sports.Api.Members;

internal static class MemberPhotoEndpoints
{
    private const int MaxPhotoBytes = 2 * 1024 * 1024;
    private const int MaxDimension = 4096;

    internal static void Map(RouteGroupBuilder athletes)
    {
        var photos = athletes.MapGroup("/{id:guid}/photo");
        photos.MapGet("", FindAsync);
        photos.MapPut("", SaveAsync).ProtectWrite(MaxPhotoBytes + 1);
        photos.MapDelete("", async (Guid id, MemberStore store, CancellationToken token) =>
            await store.RemovePhotoAsync(id, token) ? Results.NoContent() : Results.NotFound()).ProtectWrite(0);
    }

    private static async Task<IResult> FindAsync(
        Guid id, HttpContext context, MemberStore store, CancellationToken cancellationToken)
    {
        var photo = await store.FindPhotoAsync(id, cancellationToken);
        if (photo is null)
        {
            return Results.NotFound();
        }

        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        return Results.Bytes(photo.Bytes, photo.MediaType);
    }

    private static async Task<IResult> SaveAsync(
        Guid id, HttpRequest request, MemberStore store, CancellationToken cancellationToken)
    {
        var mediaType = request.ContentType;
        if (mediaType is not ("image/png" or "image/jpeg"))
        {
            return InvalidPhoto();
        }

        if (request.ContentLength > MaxPhotoBytes)
        {
            return Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Photo exceeds 2 MiB.");
        }

        var bytes = new byte[MaxPhotoBytes + 1];
        var size = await request.Body.ReadAtLeastAsync(bytes, bytes.Length, false, cancellationToken);
        if (size > MaxPhotoBytes)
        {
            return Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Photo exceeds 2 MiB.");
        }

        var payload = bytes.AsSpan(0, size);
        var valid = mediaType == "image/png" ? IsPng(payload) : IsJpeg(payload);
        if (!valid)
        {
            return InvalidPhoto();
        }

        var photo = new ProfilePhoto(payload.ToArray(), mediaType);
        return await store.SavePhotoAsync(id, photo, cancellationToken) ? Results.NoContent() : Results.NotFound();
    }

    private static bool IsPng(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 45 &&
        bytes[..16].SequenceEqual<byte>([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]) &&
        bytes[^12..^4].SequenceEqual<byte>([0, 0, 0, 0, 73, 69, 78, 68]) &&
        ValidDimensions(BinaryPrimitives.ReadUInt32BigEndian(bytes[16..]), BinaryPrimitives.ReadUInt32BigEndian(bytes[20..]));

    private static bool IsJpeg(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12 || !bytes.StartsWith<byte>([255, 216]) || !bytes.EndsWith<byte>([255, 217]))
        {
            return false;
        }

        // Walk the bounded segment headers until the frame dimensions are available.
        for (var index = 2; index + 4 < bytes.Length;)
        {
            if (bytes[index++] != 255)
            {
                return false;
            }

            var marker = bytes[index++];
            if (marker == 255)
            {
                index--;
                continue;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(bytes[index..]);
            if (length < 2 || index + length > bytes.Length || marker == 218)
            {
                return false;
            }

            if (marker is 192 or 193 or 194)
            {
                return length >= 8 && ValidDimensions(
                    BinaryPrimitives.ReadUInt16BigEndian(bytes[(index + 3)..]),
                    BinaryPrimitives.ReadUInt16BigEndian(bytes[(index + 5)..]));
            }

            index += length;
        }

        return false;
    }

    private static bool ValidDimensions(uint first, uint second) =>
        first is > 0 and <= MaxDimension && second is > 0 and <= MaxDimension;

    private static IResult InvalidPhoto() => Results.ValidationProblem(
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["photo"] = ["Select a valid JPEG or PNG image with dimensions up to 4096 pixels per side."],
        });
}
