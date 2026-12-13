import { createBuilder } from "./.aspire/modules/aspire.mjs";

const builder = await createBuilder();

const media = await builder.addMediaMTX("media");
const _rtsp = await media.rtspEndpoint();
const _rtmp = await media.rtmpEndpoint();
const _hls = await media.hlsEndpoint();
const _host = await media.host();
const _port = await media.port();
const _connectionString = await media.connectionStringExpression();
const _uri = await media.uriExpression();

await builder.build().run();
