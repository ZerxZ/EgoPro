namespace EgoPro.Backend;

public static partial class OpenSourceCreditsCatalog
{
    private static string BuildMitLicense(string copyrightLine) =>
        $"""
        MIT License

        {copyrightLine}

        Permission is hereby granted, free of charge, to any person obtaining a copy
        of this software and associated documentation files (the "Software"), to deal
        in the Software without restriction, including without limitation the rights
        to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
        copies of the Software, and to permit persons to whom the Software is
        furnished to do so, subject to the following conditions:

        The above copyright notice and this permission notice shall be included in all
        copies or substantial portions of the Software.

        THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
        IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
        FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
        AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
        LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
        OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
        SOFTWARE.
        """;

    private static string Apache2StandardNotice(string copyrightLine) =>
        $"""
        Apache License
        Version 2.0, January 2004
        http://www.apache.org/licenses/

        {copyrightLine}

        Licensed under the Apache License, Version 2.0 (the "License");
        you may not use this file except in compliance with the License.
        You may obtain a copy of the License at

            http://www.apache.org/licenses/LICENSE-2.0

        Unless required by applicable law or agreed to in writing, software
        distributed under the License is distributed on an "AS IS" BASIS,
        WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
        See the License for the specific language governing permissions and
        limitations under the License.
        """;

    private const string FreeTypeAndHarfBuzzNotice =
        """
        1. The FreeType Project License (FTL)
        -------------------------------------
        Portions of this software are copyright (c) 1996-2025 The FreeType Project
        (www.freetype.org). All rights reserved.

        Redistribution and use in source and binary forms, with or without
        modification, are permitted under the terms of The FreeType Project License
        provided that redistributions of source code retain this notice, redistributions
        in binary form acknowledge the work of the FreeType Team in documentation, and
        names of FreeType authors are not used to endorse or promote products without
        prior written permission.

        THE FREETYPE PROJECT IS PROVIDED "AS IS" WITHOUT WARRANTY OF ANY KIND, EITHER
        EXPRESSED OR IMPLIED, INCLUDING, BUT NOT LIMITED TO, WARRANTIES OF
        MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE.

        2. HarfBuzz Shaping Engine (Old MIT License)
        --------------------------------------------
        Copyright (c) 2010-2025 Behdad Esfahbod and HarfBuzz contributors.

        Permission is hereby granted, without written agreement and without license or
        royalty fees, to use, copy, modify, and distribute this software and its
        documentation for any purpose, provided that the above copyright notice and
        the following two paragraphs appear in all copies of this software.

        IN NO EVENT SHALL THE COPYRIGHT HOLDER BE LIABLE TO ANY PARTY FOR DIRECT,
        INDIRECT, SPECIAL, INCIDENTAL, OR CONSEQUENTIAL DAMAGES ARISING OUT OF THE USE
        OF THIS SOFTWARE AND ITS DOCUMENTATION.
        """;

    private static string BuildSqliteAndPclRawLicenseText() =>
        """
        1. SQLite Core Engine — Public Domain Dedication
        ------------------------------------------------
        The author or authors of SQLite dedicate any and all copyright interest in
        this software to the public domain. Anyone is free to copy, modify, publish,
        use, compile, sell, or distribute the original SQLite code, either in source
        code form or as a compiled binary, for any purpose, commercial or
        non-commercial, and by any means.

        May you do good and not evil.
        May you find forgiveness for yourself and forgive others.
        May you share freely, never taking more than you give.

        ------------------------------------------------------------------------
        2. SQLitePCLRaw (.NET Bindings) — Apache License 2.0
        ----------------------------------------------------
        """ + "\n" + Apache2StandardNotice("Copyright (c) Eric Sink and contributors");

    private const string LzmaPublicDomainText =
        """
        LZMA SDK License (Public Domain)
        --------------------------------
        LZMA SDK is written and placed in the public domain by Igor Pavlov.

        Some code in LZMA SDK is based on public domain code from other developers:
          1) PPMd var.H (2001): Dmitry Shkarin
          2) SHA-256: Wei Dai (Crypto++ library)

        Anyone is free to copy, modify, publish, use, compile, sell, or distribute the
        original LZMA SDK code, either in source code form or as a compiled binary, for
        any purpose, commercial or non-commercial, and by any means.
        """;
}
