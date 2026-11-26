using Iconclass.Core;
using Iconclass.Core.Data;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Iconclass.Import;

/// <summary>
/// Graph algorithms for the Iconclass notation DAG: canonical (primary)
/// parent selection, depth, and transitive closure.
/// </summary>
public static class IconclassGraph
{
    /// <summary>
    /// Selects the primary (canonical) parent of a notation among its
    /// parents. The rule, verified against iconclass.org on all the
    /// multi-parent notations, is: prefer the parent containing the same
    /// doubled letter as the child; else the parent which is not the
    /// child's undoubled twin; else the first one.
    /// </summary>
    /// <param name="child">The child notation.</param>
    /// <param name="parents">The parents, in the order of appearance.</param>
    /// <returns>The primary parent, or null if no parents.</returns>
    /// <exception cref="ArgumentNullException">child or parents</exception>
    public static string? SelectPrimaryParent(string child,
        IList<string> parents)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(parents);

        if (parents.Count == 0) return null;
        if (parents.Count == 1) return parents[0];

        string? pair = IcoNotationSyntax.GetDoubledLetter(child);
        if (pair != null)
        {
            string? same = parents.FirstOrDefault(p =>
                IcoNotationSyntax.GetDoubledLetter(p) == pair);
            if (same != null) return same;

            string? twin = IcoNotationSyntax.Undouble(child);
            string? other = parents.FirstOrDefault(p => p != twin);
            if (other != null) return other;
        }
        return parents[0];
    }

    /// <summary>
    /// Computes the depth of each node along its primary parent chain
    /// (roots have depth 1).
    /// </summary>
    /// <param name="primaryParents">The primary parent of each node ID
    /// (missing or null for roots).</param>
    /// <param name="ids">All the node IDs.</param>
    /// <returns>Depths by node ID.</returns>
    /// <exception cref="InvalidOperationException">cycle detected</exception>
    public static Dictionary<int, short> ComputeDepths(
        IReadOnlyDictionary<int, int?> primaryParents, IEnumerable<int> ids)
    {
        ArgumentNullException.ThrowIfNull(primaryParents);
        ArgumentNullException.ThrowIfNull(ids);

        Dictionary<int, short> depths = [];
        List<int> chain = [];

        foreach (int id in ids)
        {
            if (depths.ContainsKey(id)) continue;

            // walk up until a known depth or a root
            chain.Clear();
            int? current = id;
            short baseDepth = 0;
            while (current.HasValue)
            {
                if (depths.TryGetValue(current.Value, out short d))
                {
                    baseDepth = d;
                    break;
                }
                if (chain.Count > 1000)
                {
                    throw new InvalidOperationException(
                        $"Cycle detected in primary parents at node {id}");
                }
                chain.Add(current.Value);
                current = primaryParents.TryGetValue(current.Value,
                    out int? p) ? p : null;
            }

            for (int i = chain.Count - 1; i >= 0; i--)
                depths[chain[i]] = ++baseDepth;
        }
        return depths;
    }

    /// <summary>
    /// Computes the transitive closure of the specified edges (all parents),
    /// with the shortest distance, including self rows with distance 0.
    /// </summary>
    /// <param name="ids">All the node IDs.</param>
    /// <param name="edges">The edges.</param>
    /// <returns>Closure rows.</returns>
    public static List<IcoClosureRow> ComputeClosure(IEnumerable<int> ids,
        IEnumerable<IcoEdge> edges)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(edges);

        Dictionary<int, List<int>> parents = [];
        foreach (IcoEdge e in edges)
        {
            if (!parents.TryGetValue(e.ChildId, out List<int>? list))
            {
                list = [];
                parents[e.ChildId] = list;
            }
            list.Add(e.ParentId);
        }

        Dictionary<int, Dictionary<int, short>> memo = [];
        HashSet<int> visiting = [];

        Dictionary<int, short> GetAncestors(int id)
        {
            if (memo.TryGetValue(id, out Dictionary<int, short>? cached))
                return cached;
            if (!visiting.Add(id))
            {
                throw new InvalidOperationException(
                    $"Cycle detected in edges at node {id}");
            }

            Dictionary<int, short> result = new() { [id] = 0 };
            if (parents.TryGetValue(id, out List<int>? ps))
            {
                foreach (int p in ps)
                {
                    foreach (KeyValuePair<int, short> a in GetAncestors(p))
                    {
                        short d = (short)(a.Value + 1);
                        if (!result.TryGetValue(a.Key, out short old) ||
                            d < old)
                        {
                            result[a.Key] = d;
                        }
                    }
                }
            }

            visiting.Remove(id);
            memo[id] = result;
            return result;
        }

        List<IcoClosureRow> rows = [];
        foreach (int id in ids)
        {
            foreach (KeyValuePair<int, short> a in GetAncestors(id))
                rows.Add(new IcoClosureRow(a.Key, id, a.Value));
        }
        return rows;
    }
}
