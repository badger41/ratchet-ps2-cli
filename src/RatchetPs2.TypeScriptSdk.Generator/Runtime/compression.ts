import { inflateSync, unzlibSync, unzipSync, strFromU8 } from 'fflate';
import type { ByteBuffer, Int64 } from './contracts.js';
const zipValues = new WeakMap<ByteBuffer, Record<string, Uint8Array>>();
const zipChecksums = new WeakMap<ByteBuffer, Map<string, number>>();
function zipCrc32(bytes: ByteBuffer, name: string): number {
	let checksums = zipChecksums.get(bytes);
	if (!checksums) {
		const u16 = (p: number): number => bytes[p] | (bytes[p + 1] << 8);
		const u32 = (p: number): number => (u16(p) | (u16(p + 2) << 16)) >>> 0;
		let end = bytes.length - 22;
		while (end >= Math.max(0, bytes.length - 65557)
			&& (u32(end) !== 0x06054b50 || end + 22 + u16(end + 20) !== bytes.length)) end--;
		if (end < 0 || end < bytes.length - 65557 || u16(end + 4) !== 0 || u16(end + 6) !== 0
			|| u16(end + 8) !== u16(end + 10))
			throw new RatchetPs2.JavaScript.InvalidDataException('Invalid or multipart ZIP directory.');
		let p = u32(end + 16);
		const count = u16(end + 10), limit = p + u32(end + 12);
		if (count === 65535 || p === 0xffffffff || limit > end)
			throw new RatchetPs2.JavaScript.InvalidDataException('Unsupported ZIP64 or invalid ZIP directory bounds.');
		checksums = new Map<string, number>();
		for (let i = 0; i < count; i++) {
			if (p + 46 > limit || u32(p) !== 0x02014b50)
				throw new RatchetPs2.JavaScript.InvalidDataException('Invalid ZIP directory entry.');
			const length = u16(p + 28), size = 46 + length + u16(p + 30) + u16(p + 32);
			if (p + size > limit)
				throw new RatchetPs2.JavaScript.InvalidDataException('ZIP entry exceeds its directory.');
			const encoded = new Uint8Array(length);
			for (let j = 0; j < length; j++) encoded[j] = bytes[p + 46 + j];
			const entry = strFromU8(encoded, (u16(p + 8) & 0x0800) === 0);
			if (checksums.has(entry)) throw new RatchetPs2.JavaScript.InvalidDataException('Duplicate ZIP entry.');
			checksums.set(entry, u32(p + 16)); p += size;
		}
		zipChecksums.set(bytes, checksums);
	}
	const crc = checksums.get(name);
	if (crc === undefined) throw new RatchetPs2.JavaScript.InvalidDataException('Missing ZIP directory entry.');
	return crc;
}
function unzip(bytes: ByteBuffer): Record<string, Uint8Array> {
    let value = zipValues.get(bytes);
    if (!value) {
        value = unzipSync(Uint8Array.from(bytes));
        zipValues.set(bytes, value);
    }
    return value;
}
export const BrowserCompression = {
    Unzlib(bytes: ByteBuffer): ByteBuffer {
        const value = Uint8Array.from(bytes);
        try {
            return unzlibSync(value);
        }
        catch (error) {
            const header = value[0] * 256 + value[1];
            if ((value[0] & 15) !== 8 || (value[0] >> 4) > 7 || header % 31 !== 0 || (value[1] & 32) !== 0)
                throw error;
            return inflateSync(value.subarray(2));
        }
    },
    UnzlibBounded(bytes: ByteBuffer, expectedLength: number): ByteBuffer {
        if (!Number.isSafeInteger(expectedLength) || expectedLength < 0)
            throw new RatchetPs2.JavaScript.InvalidDataException('Invalid bounded zlib output length.');
        try {
            const value = Uint8Array.from(bytes);
            const output = new Uint8Array(expectedLength + 1);
            let inflated: Uint8Array;
            try {
                inflated = unzlibSync(value, { out: output });
            }
            catch (error) {
                const header = value[0] * 256 + value[1];
                if ((value[0] & 15) !== 8 || (value[0] >> 4) > 7 || header % 31 !== 0 || (value[1] & 32) !== 0)
                    throw error;
                inflated = inflateSync(value.subarray(2), { out: output });
            }
            if (inflated.length !== expectedLength)
                throw new Error(`Zlib output length does not match the expected ${expectedLength} bytes.`);
            return inflated;
        }
        catch (error) {
            if (error instanceof RatchetPs2.JavaScript.InvalidDataException) throw error;
            const message = error instanceof Error ? error.message : 'Unknown zlib error.';
            throw new RatchetPs2.JavaScript.InvalidDataException(message);
        }
    },
    ZipNames(bytes: ByteBuffer): string[] {
        return Object.keys(unzip(bytes));
    },
    ZipEntry(bytes: ByteBuffer, name: string): ByteBuffer {
        return unzip(bytes)[name];
    },
	ZipCrc32: zipCrc32,
    Length(bytes: ByteBuffer): Int64 {
        return System.Int64(bytes.length);
    },
};
