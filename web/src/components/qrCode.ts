import QRCode from 'qrcode'

export function qrOptions(size: number) {
  return { width: size, margin: 4, errorCorrectionLevel: 'M' } as const
}

/** 只在本地编码。空值不生成占位码，返回值和原文均不写入缓存。 */
export async function renderQrDataUrl(value: string, size = 224): Promise<string> {
  return value ? QRCode.toDataURL(value, qrOptions(size)) : ''
}
