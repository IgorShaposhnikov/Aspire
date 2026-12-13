package main

import (
	"apphost/modules/aspire"
	"log"
)

func main() {
	builder, err := aspire.CreateBuilder()
	if err != nil {
		log.Fatal(aspire.FormatError(err))
	}

	media := builder.AddMediaMTX("media")
	check(media.RtspEndpoint().Err())
	check(media.RtmpEndpoint().Err())
	check(media.HlsEndpoint().Err())
	check(media.Host().Err())
	check(media.Port().Err())
	_ = media.ConnectionStringExpression()
	_ = media.UriExpression()
	check(media.Err())

	app, err := builder.Build()
	check(err)
	check(app.Run())
}

func check(err error) {
	if err != nil {
		log.Fatal(aspire.FormatError(err))
	}
}
