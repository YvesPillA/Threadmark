// Optional artwork build. Windows builds use the checked-in multi-resolution ICO.
const fs = require('node:fs')
const path = require('node:path')
const sharp = require('sharp')
const root = path.resolve(__dirname, '..')
const src = fs.readFileSync(path.join(root, 'assets', 'threadmark.svg'))
const sizes = [256, 128, 96, 80, 64, 60, 48, 40, 32, 24, 20, 16]

async function build() {
  const master = await sharp(src, { density: 144 }).png().toBuffer()
  const directory = Buffer.alloc(6 + 16 * sizes.length)
  directory.writeUInt16LE(1, 2)
  directory.writeUInt16LE(sizes.length, 4)
  const images = []
  let offset = directory.length
  for (const [index, size] of sizes.entries()) {
    const png = await sharp(master).resize(size, size).png({compressionLevel: 9}).toBuffer()
    const pos = 6 + 16 * index
    directory[pos] = directory[pos + 1] = size % 256
    directory.writeUInt16LE(1, pos + 4)
    directory.writeUInt16LE(32, pos + 6)
    directory.writeUInt32LE(png.length, pos + 8)
    directory.writeUInt32LE(offset, pos + 12)
    images.push(png)
    offset += png.length
  }
  fs.writeFileSync(path.join(root, 'app.ico'), Buffer.concat([directory, ...images]))
  if (process.argv[2]) await sharp(master).resize(512).png().toFile(process.argv[2])
}
build().catch(error => { console.error(error); process.exitCode = 1 })
