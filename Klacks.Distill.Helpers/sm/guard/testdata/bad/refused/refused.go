// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package refused names every function of guard.RefusedSignal once (as a method or function value, never called); the guard
// must report each one.
package refused

import (
	"go.mau.fi/mautrix-signal/pkg/signalmeow"
	"go.mau.fi/mautrix-signal/pkg/signalmeow/web"
)

func names(cli *signalmeow.Client, ws *web.SignalWebsocket) []any {
	return []any{
		cli.SendMessage, cli.SendGroupMessage, cli.SendGroupUpdate, cli.SendContactSyncRequest, cli.SendStorageMasterKeyRequest,
		cli.ReportSpam,
		cli.UpdateDeviceName, cli.RegisterFCM, cli.RegisterAPNs, cli.RegisterCapabilities,
		cli.LookupPhone, cli.ResolveUsername, cli.ResolveUsernameLink, cli.ContactByE164, cli.RetrieveProfileByID,
		cli.FetchExpiringProfileKeyCredentialById, cli.DownloadUserAvatar,
		cli.GetGroupHistoryPage, cli.UpdateGroup, cli.CreateGroup, cli.DownloadGroupAvatar, cli.UploadGroupAvatar,
		signalmeow.DownloadAttachmentWithPointer, signalmeow.DownloadAttachment, cli.UploadAttachment,
		signalmeow.DownloadStickerPackManifest, signalmeow.DownloadStickerPackItem, cli.UploadStickerPack,
		cli.WaitForTransfer, cli.FetchAndProcessTransfer,
		cli.QueueStorageSync, cli.StorageSync, cli.FetchStorage, cli.RegisterAllPreKeys, cli.RegisterPreKeys,
		cli.CheckAndUploadNewPreKeys, cli.FetchAndProcessPreKey,
		cli.ForceReconnect, ws.ForceReconnect, cli.StartWebsockets,
		signalmeow.TypingMessage, signalmeow.DeliveredReceiptMessageForTimestamps, signalmeow.ReadReceptMessageForTimestamps,
	}
}
