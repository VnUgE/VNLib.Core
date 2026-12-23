/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.Plugins.Essentials
* File: FileProcessorCompatMiddleware.cs 
*
* FileProcessorCompatMiddleware.cs is part of VNLib.Plugins.Essentials 
* which is part of the larger VNLib collection of libraries and utilities.
*
* VNLib.Plugins.Essentials is free software: you can redistribute it and/or modify 
* it under the terms of the GNU Affero General Public License as 
* published by the Free Software Foundation, either version 3 of the
* License, or (at your option) any later version.
*
* VNLib.Plugins.Essentials is distributed in the hope that it will be useful,
* but WITHOUT ANY WARRANTY; without even the implied warranty of
* MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
* GNU Affero General Public License for more details.
*
* You should have received a copy of the GNU Affero General Public License
* along with this program.  If not, see https://www.gnu.org/licenses/.
*/

using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;

using Microsoft.Win32.SafeHandles;

using VNLib.Net.Http;
using VNLib.Plugins.Essentials.Extensions;
using VNLib.Plugins.Essentials.Middleware;
using VNLib.Utils.Logging;

namespace VNLib.Plugins.Essentials.Content
{
    /*
     * This middleware is a compatibility wrapper for the file processor that was 
     * previously integrated within EventProcessor. It's job is to actually open
     * and send file streams when all other middleware has completed and returned.
     * 
     * It uses the post-process hook to read the completed args and send a file 
     * if the request needs a file-based response. 
     * 
     * It can run with default priority since no work happens in ProcessAsync
     * and assumes that no other middleware mutates the processing args after
     * this middleware has mutated them
     */
    [MiddlewareImpl]
    internal sealed class FileProcessorCompatMiddleware(FileProcessorConfig config) : IHttpMiddleware
    {
        /// <inheritdoc/>
        public ValueTask<FileProcessArgs> ProcessAsync(HttpEntity entity)
            => ValueTask.FromResult(FileProcessArgs.Continue);

        internal FileProcessArgs SendFile(HttpEntity entity, string? fileName)
        {
            //If the file was not set or the request method is not a GET (or HEAD), return not-found
            if (fileName is null || (entity.Server.Method & (HttpMethod.GET | HttpMethod.HEAD)) == 0)
            {
                return FileProcessArgs.NotFound;
            }

            // Determine if client accepts the file content type
            ContentType fileType = HttpHelpers.GetContentTypeFromFile(fileName);
            
            if (config.CheckAccepts && !entity.Server.Accepts(fileType))
            {
                // Unacceptable content type                    
                return VirtualSkip(entity, HttpStatusCode.NotAcceptable);
            }

            config.Logger.Verbose("Sending file {file} for request {req}", fileName, entity.GetHashCode());

            SafeFileHandle? fileHandle = null;

            try
            {
                //Open the file handle directly, reading will always be sequentially read and async

#pragma warning disable CA2000 // Dispose objects before losing scope
                fileHandle = File.OpenHandle(
                    fileName,
                    mode: FileMode.Open,
                    access: FileAccess.Read,
                    options: FileOptions.SequentialScan | FileOptions.Asynchronous
                );
#pragma warning restore CA2000 // Dispose objects before losing scope

                // Confirm the file has proper/readable attributes
                {
                    // Calling on open file handle should be the fastest operation, data may
                    // already be cached by runtime or kernel. This can cause one system call
                    FileAttributes att = File.GetAttributes(fileHandle);
                    if (
                        (att & config.AllowedAttributes) == 0 ||
                        (att & config.DisallowedAttributes) > 0
                    )
                    {
                        return FileProcessArgs.NotFound;
                    }
                }

                // Handle not-modified since
                if (config.Support304)
                {
                    // Read modified time directly of open handle now that it's open (can cause one system call)
                    DateTime fileLastModified = File.GetLastWriteTimeUtc(fileHandle);
                
                    DateTimeOffset? ifModifiedSince = entity.Server.LastModified();

                    // If set, and not modified since, then close the file and set status code
                    if (ifModifiedSince.HasValue && ifModifiedSince.Value > fileLastModified)
                    {
                        // File has not been modified 
                        return VirtualSkip(entity, HttpStatusCode.NotModified);
                    }

                    //set last modified time as the files last write time
                    entity.Server.LastModified(fileLastModified);
                }

                DirectFileStream dfs = new (fileHandle);

                // Optionally support sending 304s 
                if (config.SupportPartialContent)
                {
                    long endOffset = checked((long)entity.Server.Range.End);
                    long startOffset = checked((long)entity.Server.Range.Start);

                    //Follows rfc7233 -> https://www.rfc-editor.org/rfc/rfc7233#section-1.2
                    switch (entity.Server.Range.RangeType)
                    {
                        case HttpRangeType.FullRange:
                            {
                                if (endOffset > dfs.Length || endOffset - startOffset < 0)
                                {
                                    //The start offset is greater than the file length, return range not satisfiable
                                    entity.Server.Headers[HttpResponseHeader.ContentRange] = $"bytes */{dfs.Length}";
                                    entity.CloseResponse(HttpStatusCode.RequestedRangeNotSatisfiable);
                                }
                                else
                                {
                                    //Seek the stream to the specified start position
                                    dfs.Seek(startOffset, SeekOrigin.Begin);

                                    //Set range header, by passing the actual full content size
                                    entity.SetContentRangeHeader(entity.Server.Range, dfs.Length);

                                    //Send the response, with actual response length (diff between stream length and position)
                                    entity.CloseResponse(HttpStatusCode.PartialContent, fileType, dfs, endOffset - startOffset + 1);
                                    fileHandle = null; // clear df ref
                                }

                                goto Close;
                            }
                        case HttpRangeType.FromStart:
                            {
                                if (startOffset > dfs.Length)
                                {
                                    //The start offset is greater than the file length, return range not satisfiable
                                    entity.Server.Headers[HttpResponseHeader.ContentRange] = $"bytes */{dfs.Length}";
                                    entity.CloseResponse(HttpStatusCode.RequestedRangeNotSatisfiable);
                                }
                                else
                                {
                                    //Seek the stream to the specified start position
                                    dfs.Seek(startOffset, SeekOrigin.Begin);

                                    entity.SetContentRangeHeader(entity.Server.Range, dfs.Length);

                                    entity.CloseResponse(HttpStatusCode.PartialContent, fileType, dfs, dfs.Length - dfs.Position);
                                    fileHandle = null; // clear df ref
                                }

                                goto Close;
                            }
                        case HttpRangeType.FromEnd:
                            {
                                if (endOffset > dfs.Length)
                                {
                                    //The end offset is greater than the file length, return range not satisfiable
                                    entity.Server.Headers[HttpResponseHeader.ContentRange] = $"bytes */{dfs.Length}";
                                    entity.CloseResponse(HttpStatusCode.RequestedRangeNotSatisfiable);
                                }
                                else
                                {
                                    //Seek the stream to the specified end position, server auto range will handle the rest
                                    dfs.Seek(-endOffset, SeekOrigin.End);

                                    entity.SetContentRangeHeader(entity.Server.Range, dfs.Length);

                                    entity.CloseResponse(HttpStatusCode.PartialContent, fileType, dfs, dfs.Length - dfs.Position);
                                    fileHandle = null; // clear df ref
                                }
                                goto Close;
                            }
                            
                    }

                    // Fall through or partial content disabled, return entire file
                }
                
                entity.CloseResponse(HttpStatusCode.OK, fileType, dfs, dfs.Length);
                fileHandle = null; // clear df ref

            Close:

                return FileProcessArgs.Continue;
            }
            catch (IOException ioe)
            {
                config.Logger.Information(ioe, "Unhandled exception during file opening.");
                return VirtualSkip(entity, HttpStatusCode.Locked);
            }
            finally
            {
                // Close the file handle if it was abandoned
                fileHandle?.Dispose();
            }
        }

        /// <inheritdoc/>
        public void VolatilePostProcess(HttpEntity entity, ref FileProcessArgs args)
        {
            try
            {                
                string? filePath;

                switch (args.Routine)
                {
                    case FpRoutine.VirtualSkip:     // The router chose to send the request itself, awkward but allowed
                    case FpRoutine.Redirect:        // EventProcessor handles redirects
                    case FpRoutine.Error:           // All other error conditions, pass through
                    case FpRoutine.Deny:
                    case FpRoutine.NotFound:
                        return;

                    // DANGER! FQ Assumes the supplied file path is trusted and sent directly to the filesystem!
                    case FpRoutine.ServeOtherFQ:
                        filePath = args.Alternate;
                        break;

                        // Untrusted relative path
                    case FpRoutine.ServeOther:
                        filePath = config.GetFilePath.Invoke(entity, args.Alternate);
                        break;

                        // Continue with untrusted uri request path
                    case FpRoutine.Continue:
                    default:
                        filePath = config.GetFilePath.Invoke(entity, entity.Server.Path);
                        break;
                }
           
                args = SendFile(entity, filePath);
            }
            catch (Exception ex)
            {
                config.Logger.Error(ex, "An error occurred while sending a file to the user. Suppressing to prevent post-process-cascade");
                args = FileProcessArgs.Error;
            }
        }

        private static FileProcessArgs VirtualSkip(HttpEntity entity, HttpStatusCode code)
        {
            entity.CloseResponse(code);
            return FileProcessArgs.VirtualSkip;
        }
    }
}
