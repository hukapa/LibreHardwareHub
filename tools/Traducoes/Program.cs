// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Compares every L("...") of the application with the files of Resources/Languages. Exit code 1 when a language has a
// sentence missing, one nobody uses, or different values ({0}, {1}...) from the Portuguese text.
string project = Path.GetFullPath(args.Length > 0 ? args[0] : "LibreHardwareMonitor.Windows.Forms");
HashSet<string> keys = new();
HashSet<string> literals = new();

foreach (string file in Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories))
{
    if (Regex.IsMatch(file, @"[\\/](obj|bin)[\\/]"))
        continue;

    foreach (SyntaxNode node in CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot().DescendantNodes())
    {
        if (node is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            literals.Add(literal.Token.ValueText);
        else if (node is InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "L" }, ArgumentList.Arguments: [var argument] } && Key(argument.Expression) is string key)
            keys.Add(key);
    }
}

int problems = 0;
foreach (string file in Directory.EnumerateFiles(Path.Combine(project, "Resources", "Languages"), "*.json"))
{
    Dictionary<string, string> table = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file));
    Report(file, "por traduzir", keys.Where(k => !table.ContainsKey(k)));
    Report(file, "sem uso", table.Keys.Where(k => !keys.Contains(k) && !literals.Contains(k)));
    Report(file, "valores diferentes do original", table.Where(e => Values(e.Key) != Values(e.Value)).Select(e => e.Key));
    Console.WriteLine($"{Path.GetFileName(file)}: {table.Count} textos");
}

return problems == 0 ? 0 : 1;

void Report(string file, string problem, IEnumerable<string> texts)
{
    foreach (string text in texts)
    {
        problems++;
        Console.WriteLine($"{Path.GetFileName(file)}: {problem}: {JsonSerializer.Serialize(text, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })}");
    }
}

static string Values(string text) => string.Join(' ', Regex.Matches(text, @"\{\d+[^}]*\}").Select(m => m.Value).Distinct().Order());

// The same key the application builds in LocText; null when the text is only known while running.
static string Key(ExpressionSyntax text)
{
    List<ExpressionSyntax> parts = new();
    for (; text is BinaryExpressionSyntax sum && sum.IsKind(SyntaxKind.AddExpression); text = sum.Left)
        parts.Insert(0, sum.Right);
    parts.Insert(0, text);

    StringBuilder key = new();
    int count = 0;
    foreach (ExpressionSyntax part in parts)
    {
        if (part is LiteralExpressionSyntax literal)
            key.Append(literal.Token.ValueText);
        else if (part is InterpolatedStringExpressionSyntax interpolated)
        {
            foreach (InterpolatedStringContentSyntax content in interpolated.Contents)
                key.Append(content is InterpolatedStringTextSyntax plain ? plain.TextToken.ValueText.Replace("{", "{{").Replace("}", "}}") : $"{{{count++}}}");
        }
        else
            return null;
    }

    return key.ToString();
}
