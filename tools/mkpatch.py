# Build the Japanese patch for "nonand2" from the original game files and the translated files.
#
#   python -I mkpatch.py <orig_dir> <translated_dir> <out.n2jp> [--fix fixes.json] [--exclude name,name]
#                        [--build <dir>] [--title T] [--version V] [--build-id B]
#
# The patch holds, for every object that differs, a delta against the original object (and, for
# pictures, against the original pixel data in the .resS file). It contains no original game data:
# only the bytes that are new. Applying it rebuilds the asset file with the same layout rule the
# game's own files use (objects in their original order, each aligned to 8 bytes).
import sys, os, struct, json, zlib, hashlib, bisect, argparse, collections
sys.stdout.reconfigure(encoding='utf-8')
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from uassets import Assets

FILES = [('resources.assets', 'resources.assets.resS'), ('sharedassets0.assets', '')]
KEY, STRIDE, MIN_MATCH, MIN_PIXEL_RUN = 8, 4, 16, 64


def common_prefix(a, i, b, j):
    n = min(len(a) - i, len(b) - j)
    k, step = 0, 32
    while k < n:
        s = min(step, n - k)
        x, y = a[i + k:i + k + s], b[j + k:j + k + s]
        if x == y:
            k += s
            step = min(step * 2, 1 << 16)
            continue
        lo, hi = 0, s
        while hi - lo > 1:
            mid = (lo + hi) // 2
            if x[:mid] == y[:mid]:
                lo = mid
            else:
                hi = mid
        return k + lo
    return n


def delta(O, N):
    """Ops turning O into N: ('D', bytes) or ('C', offset in O, length)."""
    idx = {}
    for p in range(0, len(O) - KEY + 1, STRIDE):
        idx.setdefault(O[p:p + KEY], []).append(p)
    ops, j, lit, sp, n = [], 0, 0, 0, len(N)
    while j <= n - KEY:
        c = idx.get(N[j:j + KEY])
        if c:
            i = bisect.bisect_left(c, sp)
            best_pos, best_len = -1, 0
            for cand in ((c[i],) if i < len(c) else ()) + ((c[i - 1],) if i > 0 else ()) + (c[0],):
                l = common_prefix(O, cand, N, j)
                if l > best_len:
                    best_pos, best_len = cand, l
            b = 0
            while j - b > lit and best_pos - b > 0 and O[best_pos - b - 1] == N[j - b - 1]:
                b += 1
            if best_len + b >= MIN_MATCH:
                if j - b > lit:
                    ops.append(('D', N[lit:j - b]))
                ops.append(('C', best_pos - b, best_len + b))
                j += best_len
                lit, sp = j, best_pos + best_len
                continue
        j += 1
    if lit < n:
        ops.append(('D', N[lit:]))
    return ops


def pixel_delta(S, s_off, data):
    """Same-position comparison of new pixel data with the original pixel data S (from .resS)."""
    ops, n, k, lit = [], len(data), 0, 0
    if S is None or len(S) != n:
        return [('D', data)]
    while k < n:
        l = common_prefix(S, k, data, k)
        if l >= MIN_PIXEL_RUN:
            if k > lit:
                ops.append(('D', data[lit:k]))
            ops.append(('S', s_off + k, l))
            k += l
            lit = k
        else:
            # skip to the next position where the two agree again
            k += l + 1
            while k < n and S[k] != data[k]:
                k += 1
    if lit < n:
        ops.append(('D', data[lit:]))
    return ops


def texture_parts(raw):
    """(header up to and including the data length, pixel data, rest) of a Texture2D with embedded data."""
    nlen = struct.unpack_from('<i', raw, 0)[0]
    p = ((4 + nlen + 3) & ~3) + 8
    w, h, size = struct.unpack_from('<iii', raw, p)
    q = raw.find(struct.pack('<i', size), p + 24)
    while q != -1 and q + 4 + size > len(raw):
        q = raw.find(struct.pack('<i', size), q + 1)
    if q == -1 or size == 0:
        return None
    return raw[:q + 4], raw[q + 4:q + 4 + size], raw[q + 4 + size:]


def stream_ref(raw, stream_name):
    i = raw.rfind(stream_name.encode())
    if i < 16:
        return None
    off, n = struct.unpack_from('<QI', raw, i - 16)
    return (off, n) if n else None


def apply_ops(ops, O, stream):
    out = bytearray()
    for op in ops:
        if op[0] == 'D':
            out += op[1]
        elif op[0] == 'C':
            out += O[op[1]:op[1] + op[2]]
        else:
            stream.seek(op[1])
            out += stream.read(op[2])
    return bytes(out)


def rebuild(A, new_raw):
    """The asset file with some objects replaced: original order, 8-byte alignment."""
    d = A.data
    order = sorted(range(len(A.objects)), key=lambda i: A.objects[i][1])
    out = bytearray(d[:A.objects[order[0]][1]])
    for i in order:
        pid, off, size = A.objects[i][:3]
        out += b'\0' * ((-(len(out) - A.data_offset)) % 8)
        raw = new_raw.get(pid)
        if raw is None:
            raw = d[off:off + size]
        struct.pack_into('<qI', out, A.table_pos + i * 24 + 8, len(out) - A.data_offset, len(raw))
        out += raw
    struct.pack_into('>q', out, 24, len(out))
    return bytes(out)


def text_asset_replace(raw, edit):
    """Run edit(bytes)->bytes on the text of a TextAsset and rebuild the object."""
    n = struct.unpack_from('<i', raw, 0)[0]
    p = (4 + n + 3) & ~3
    m = struct.unpack_from('<i', raw, p)[0]
    body = raw[p + 4:p + 4 + m]
    again = raw[:p] + struct.pack('<i', len(body)) + body + b'\0' * ((-len(body)) % 4)
    assert again == raw, 'unexpected TextAsset layout'
    new = edit(body)
    return raw[:p] + struct.pack('<i', len(new)) + new + b'\0' * ((-len(new)) % 4)


def pstr(s):
    b = s.encode('utf-8')
    return struct.pack('<H', len(b)) + b


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('orig'); ap.add_argument('mod'); ap.add_argument('out')
    ap.add_argument('--fix'); ap.add_argument('--exclude', default=''); ap.add_argument('--build')
    ap.add_argument('--title', default='nonand2 Japanese patch'); ap.add_argument('--version', default='1.0.0')
    ap.add_argument('--build-id', default='')
    ap.add_argument('--orig-suffix', default='')
    a = ap.parse_args()
    exclude = set(x for x in a.exclude.split(',') if x)
    fixes = json.load(open(a.fix, encoding='utf-8')) if a.fix else []
    body = bytearray(pstr(a.title) + pstr(a.version) + pstr(a.build_id) + struct.pack('<I', len(FILES)))
    for name, stream_name in FILES:
        po = os.path.join(a.orig, name + a.orig_suffix)
        A, B = Assets(po), Assets(os.path.join(a.mod, name))
        assert [o[0] for o in A.objects] == [o[0] for o in B.objects], 'object lists differ'
        stream = open(os.path.join(a.orig, stream_name), 'rb') if stream_name else None
        new_raw, entries, stat = {}, [], collections.Counter()
        for oa, ob in zip(A.objects, B.objects):
            O, N = A.raw(oa), B.raw(ob)
            nm = A.name_of(oa) if oa[3] in (28, 49, 213) else None
            if oa[3] == 49:
                for fx in fixes:
                    if fx['asset'] == nm:
                        def edit(t, fx=fx):
                            for old, new, count in fx['replace']:
                                assert t.count(old.encode()) == count, (old, t.count(old.encode()), count)
                                t = t.replace(old.encode(), new.encode())
                            return t
                        N = text_asset_replace(N, edit)
                        stat['fixed text assets'] += 1
            if O == N:
                continue
            if nm in exclude:
                stat['excluded'] += 1
                continue
            ops = None
            if oa[3] == 28:
                parts = texture_parts(N)
                if parts:
                    S, s_off = None, 0
                    ref = stream_ref(O, stream_name) if stream_name else None
                    if ref:
                        stream.seek(ref[0]); S = stream.read(ref[1]); s_off = ref[0]
                    ops = [('D', parts[0])] + pixel_delta(S, s_off, parts[1]) + ([('D', parts[2])] if parts[2] else [])
            if ops is None:
                ops = delta(O, N)
            assert apply_ops(ops, O, stream) == N, 'delta does not reproduce object %d' % oa[0]
            new_raw[oa[0]] = N
            enc = bytearray()
            for op in ops:
                if op[0] == 'D':
                    enc += struct.pack('<BI', 0, len(op[1])) + op[1]; stat['new bytes'] += len(op[1])
                elif op[0] == 'C':
                    enc += struct.pack('<BII', 1, op[1], op[2]); stat['copied from original object'] += op[2]
                else:
                    enc += struct.pack('<BqI', 2, op[1], op[2]); stat['copied from original pictures'] += op[2]
            entries.append(struct.pack('<qIII', oa[0], len(O), len(N), len(ops)) + bytes(enc))
            stat['objects'] += 1
            stat['class %d' % oa[3]] += 1
        out = rebuild(A, new_raw)
        # self-check: the rebuilt file parses and every object is what we expect
        tmp = os.path.join(a.build or os.path.dirname(os.path.abspath(a.out)), name)
        os.makedirs(os.path.dirname(tmp), exist_ok=True)
        open(tmp, 'wb').write(out)
        C = Assets(tmp)
        for oa, oc in zip(A.objects, C.objects):
            assert C.raw(oc) == new_raw.get(oa[0], A.raw(oa)), 'rebuilt object %d is wrong' % oa[0]
        same_as_mod = out == B.data
        diff_from_mod = [oc[0] for ob, oc in zip(B.objects, C.objects) if B.raw(ob) != C.raw(oc)]
        if not a.build:
            os.remove(tmp)
        body += pstr(name) + struct.pack('<q', len(A.data)) + hashlib.sha256(A.data).digest()
        body += struct.pack('<q', len(out)) + hashlib.sha256(out).digest() + pstr(stream_name)
        body += struct.pack('<qII', A.table_pos, len(A.objects), len(entries)) + b''.join(entries)
        print('%s: %s' % (name, dict(stat)))
        print('   original %d bytes sha256 %s' % (len(A.data), hashlib.sha256(A.data).hexdigest()))
        print('   result   %d bytes sha256 %s' % (len(out), hashlib.sha256(out).hexdigest()))
        print('   byte-identical to the translated input file: %s; objects that differ from it: %s' % (same_as_mod, diff_from_mod[:12]))
    comp = zlib.compressobj(9, zlib.DEFLATED, -15)
    packed = comp.compress(bytes(body)) + comp.flush()
    open(a.out, 'wb').write(b'N2JP' + struct.pack('<II', 1, len(body)) + packed)
    print('patch: %d bytes (%d before compression) -> %s' % (12 + len(packed), len(body), a.out))


main()
