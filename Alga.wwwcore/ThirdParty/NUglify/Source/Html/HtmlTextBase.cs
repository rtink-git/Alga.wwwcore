#nullable disable
// Copyright (c) Alexandre Mutel. All rights reserved.
// This file is licensed under the BSD-Clause 2 license. 
// See the license.txt file in the project root for more information.

using AlgaVendored.NUglify.Helpers;

namespace AlgaVendored.NUglify.Html
{
    /// <summary>
    /// HTML base class for text nodes.
    /// </summary>
    /// <seealso cref="AlgaVendored.NUglify.Html.HtmlNode" />
    public abstract class HtmlTextBase : HtmlNode
    {
        public StringSlice Slice;
    }
}