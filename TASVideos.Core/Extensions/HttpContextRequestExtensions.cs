using System.Net;
using Microsoft.AspNetCore.Http;

namespace TASVideos.Extensions;

public static class HttpContextRequestExtensions
{
	extension(HttpRequest? request)
	{
		public bool MinorEdit() => request.FormBoolValue("MinorEdit");

		private bool FormBoolValue(string key)
		{
			if (request is null || !request.HasFormContentType)
			{
				return false;
			}

			if (request.Form.TryGetValue(key, out var val))
			{
				if (val == "on")
				{
					return true;
				}

				if (bool.TryParse(val, out var parsedBool))
				{
					return parsedBool;
				}
			}

			return false;
		}
	}

	public static IPAddress? ActualIpAddress(this HttpContext context)
	{
		var forwardedIp = context.Request.Headers["X-Forwarded-For"];
		if (!string.IsNullOrWhiteSpace(forwardedIp))
		{
			var result = IPAddress.TryParse(forwardedIp, out var address);
			if (result)
			{
				return address;
			}
		}

		return context.Connection.RemoteIpAddress;
	}
}
