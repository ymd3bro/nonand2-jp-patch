# Minimal read-only reader for Unity SerializedFile (.assets), format version 22 (Unity 2022).
# Only what is needed to list objects and read TextAsset / named objects.
import struct


class Assets:
    def __init__(self, path):
        with open(path, 'rb') as f:
            self.data = f.read()
        d = self.data
        ver = struct.unpack_from('>I', d, 8)[0]
        if ver < 22:
            raise ValueError('unsupported version %d' % ver)
        self.version = ver
        self.endian = '<' if d[16] == 0 else '>'
        self.metadata_size, self.file_size, self.data_offset = struct.unpack_from('>IqQ', d, 20)[0], struct.unpack_from('>q', d, 24)[0], struct.unpack_from('>q', d, 32)[0]
        e = self.endian
        p = 48
        end = d.index(b'\0', p)
        self.unity_version = d[p:end].decode()
        p = end + 1
        self.platform = struct.unpack_from(e + 'i', d, p)[0]; p += 4
        self.has_type_tree = d[p] != 0; p += 1
        n_types = struct.unpack_from(e + 'i', d, p)[0]; p += 4
        self.types = []
        for _ in range(n_types):
            class_id = struct.unpack_from(e + 'i', d, p)[0]; p += 4
            p += 1                                  # isStripped
            script_index = struct.unpack_from(e + 'h', d, p)[0]; p += 2
            script_id = None
            if class_id == 114:
                script_id = d[p:p + 16]; p += 16
            p += 16                                 # old type hash
            if self.has_type_tree:
                n_nodes, str_size = struct.unpack_from(e + 'ii', d, p); p += 8
                p += n_nodes * 32 + str_size
                n_dep = struct.unpack_from(e + 'i', d, p)[0]; p += 4
                p += n_dep * 4
            self.types.append((class_id, script_index, script_id))
        n_obj = struct.unpack_from(e + 'i', d, p)[0]; p += 4
        self.table_pos = (p + 3) & ~3
        self.objects = []
        for _ in range(n_obj):
            p = (p + 3) & ~3
            path_id, start, size, type_index = struct.unpack_from(e + 'qqIi', d, p); p += 24
            self.objects.append((path_id, self.data_offset + start, size, self.types[type_index][0], type_index))
        self.by_id = {o[0]: o for o in self.objects}

    def raw(self, obj):
        return self.data[obj[1]:obj[1] + obj[2]]

    def name_of(self, obj):
        """First field as an aligned string (valid for named objects such as TextAsset)."""
        d = self.data
        n = struct.unpack_from(self.endian + 'i', d, obj[1])[0]
        if n < 0 or n > 300 or n + 4 > obj[2]:
            return None
        try:
            return d[obj[1] + 4:obj[1] + 4 + n].decode('utf-8')
        except UnicodeDecodeError:
            return None

    def text_asset(self, obj):
        """(name, bytes) of a TextAsset (class 49)."""
        d = self.data
        e = self.endian
        p = obj[1]
        n = struct.unpack_from(e + 'i', d, p)[0]; p += 4
        name = d[p:p + n].decode('utf-8', 'replace'); p += n
        p = (p + 3) & ~3
        m = struct.unpack_from(e + 'i', d, p)[0]; p += 4
        return name, d[p:p + m]
