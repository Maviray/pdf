"""Writes vp8-samples.txt: the SHA-256 of the samples that libwebp's dwebp gives for each kind of VP8 data that the tests
write (P4.12 plan, Task 2). It is run by hand, once for each change to the kinds:

1. Run Vp8DecoderTests with MAVIRAY_PDF_WRITE_VP8_KINDS naming a folder. It writes each kind there as a WebP.
2. From this folder: python -I make_vp8_samples.py <dwebp> <that folder>

The samples are luma, blue chroma and red chroma, row by row, cut to the picture's size, as `dwebp -yuv` writes them. They
are those of dwebp's plain code (-noasm). The script names the files for which its SSE code gives others: the RFC has
coefficients that no encoder writes overflow 16 bits, and the two treat that differently."""
import concurrent.futures
import hashlib
import pathlib
import subprocess
import sys
import tempfile

VERSION = '1.6.0'
ARCHIVE = 'libwebp-1.6.0-windows-x64.zip'
ARCHIVE_SHA256 = '48886f506b21f62e4661f0f4cbfca19800897c385128e8902542d29a950c93f1'


def samples(dwebp, path, folder, *options):
    """The SHA-256 of the samples of the file at `path`, or 'refused'."""
    out = pathlib.Path(folder, path.stem + ''.join(options) + '.yuv')
    done = subprocess.run([dwebp, path, '-nodither', *options, '-yuv', '-o', out], capture_output=True)
    if done.returncode != 0:
        return 'refused'
    data = path.read_bytes()
    width, height = (int.from_bytes(data[at:at + 2], 'little') & 0x3FFF for at in (26, 28))
    count = width * height + 2 * ((width + 1) // 2) * ((height + 1) // 2)
    planes = out.read_bytes()
    assert len(planes) >= count, path
    return hashlib.sha256(planes[:count]).hexdigest()


def main(dwebp, kinds):
    said = subprocess.run([dwebp, '-version'], capture_output=True, text=True).stdout.split()[0]
    assert said == VERSION, said
    paths = sorted(pathlib.Path(kinds).glob('*.webp'))
    with tempfile.TemporaryDirectory() as folder, concurrent.futures.ThreadPoolExecutor(8) as pool:
        plain = list(pool.map(lambda path: samples(dwebp, path, folder, '-noasm'), paths))
        fast = list(pool.map(lambda path: samples(dwebp, path, folder), paths))
    for path, one, other in zip(paths, plain, fast):
        if one != other:
            print('other samples by SSE code:', path.stem)
    lines = [
        f'# Made by make_vp8_samples.py with dwebp {VERSION} from {ARCHIVE},',
        f'# whose SHA-256 is {ARCHIVE_SHA256}.',
        *(f'{digest}  {path.stem}' for path, digest in zip(paths, plain)),
    ]
    pathlib.Path('vp8-samples.txt').write_bytes(('\r\n'.join(lines) + '\r\n').encode('ascii'))
    print(len(paths), 'files,', plain.count('refused'), 'refused')


if __name__ == '__main__':
    main(*sys.argv[1:])
