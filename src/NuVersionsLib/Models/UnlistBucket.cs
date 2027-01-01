/*
    NuVersionsLib
    Copyright (C) 2026 Alastair Lundy

    This program is free software: you can redistribute it and/or modify
    it under the terms of the GNU Lesser General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
     any later version.

    This program is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU Lesser General Public License
    along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

namespace NuVersionsLib.Models;

/// <summary>
/// The unlisting outcome a requested version is assigned to in an unlist plan.
/// </summary>
public enum UnlistBucket
{
    /// <summary>
    /// The version exists and is listed, so it needs an unlist request.
    /// </summary>
    ToUnlist,

    /// <summary>
    /// The version exists on the server but is already unlisted.
    /// </summary>
    AlreadyUnlisted,

    /// <summary>
    /// The server does not know about the version.
    /// </summary>
    NotOnServer
}
