//
// Copyright (c) PureGram Desktop Team 2026
// Distributed under GNU GPL v3.0
//

#nullable enable

using System.Collections.Concurrent;
using System.Collections.Generic;
using Telegram.PureGram.Models;
using Telegram.Td.Api;

namespace Telegram.PureGram.Guard
{
    /// <summary>
    /// PuregramFileOriginTracker solves TDLib's Zero-Byte choke-point limitation.
    /// Because TDLib's DownloadFile(fileId, ...) accepts only a fileId without chatId context,
    /// this tracker maintains a high-speed O(1) concurrent registry mapping every discovered
    /// fileId back to its originating canonical peer ID.
    /// </summary>
    public static class PuregramFileOriginTracker
    {
        private static readonly ConcurrentDictionary<int, long> _fileToPeerMap = new();

        /// <summary>
        /// Registers a single file ID associated with a peer.
        /// </summary>
        public static void RegisterFile(int fileId, long canonicalPeerId)
        {
            if (fileId != 0 && canonicalPeerId != 0)
            {
                _fileToPeerMap[fileId] = canonicalPeerId;
            }
        }

        /// <summary>
        /// Registers a collection of file IDs associated with a peer.
        /// </summary>
        public static void RegisterFiles(IEnumerable<int> fileIds, long canonicalPeerId)
        {
            if (fileIds == null || canonicalPeerId == 0)
            {
                return;
            }

            foreach (var id in fileIds)
            {
                if (id != 0)
                {
                    _fileToPeerMap[id] = canonicalPeerId;
                }
            }
        }

        /// <summary>
        /// Attempts to resolve the canonical peer ID that owns this file ID.
        /// </summary>
        public static bool TryGetPeer(int fileId, out long canonicalPeerId)
        {
            return _fileToPeerMap.TryGetValue(fileId, out canonicalPeerId);
        }

        /// <summary>
        /// Checks if a peer ID represents a normal 1:1 human chat (canonicalPeerId > 0) or basic group.
        /// Only channels and supergroups (-100...) or explicitly blocked bots are subject to media gating.
        /// </summary>
        public static bool IsExemptPeer(long canonicalPeerId)
        {
            if (canonicalPeerId > 0)
            {
                return ContentGuardManager.Instance.Decide(canonicalPeerId) != ChannelStatus.BLOCKED;
            }

            if (canonicalPeerId < 0 && !canonicalPeerId.ToString().StartsWith("-100", System.StringComparison.Ordinal))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Checks if a file belongs to a peer that is not explicitly ALLOWED,
        /// taking into account active 60-second AI inspection bypass windows.
        /// </summary>
        public static bool IsFileBlocked(int fileId, out long canonicalPeerId)
        {
            if (_fileToPeerMap.TryGetValue(fileId, out canonicalPeerId))
            {
                // Exempt 1:1 human chats (canonicalPeerId > 0) and basic groups
                if (IsExemptPeer(canonicalPeerId))
                {
                    return false;
                }

                // If the channel is undergoing active AI inspection, allow temporary bypass for its thumbnail
                if (ContentGuardManager.Instance.IsBypassModeForChannel(canonicalPeerId))
                {
                    return false;
                }

                var status = ContentGuardManager.Instance.Decide(canonicalPeerId);
                return status != ChannelStatus.ALLOWED;
            }

            canonicalPeerId = 0;
            return false;
        }

        /// <summary>
        /// Registers all file IDs found within a chat's profile photo.
        /// </summary>
        public static void RegisterChatPhoto(ChatPhotoInfo? photo, long canonicalPeerId)
        {
            if (photo == null || canonicalPeerId == 0)
            {
                return;
            }

            if (photo.Small != null && photo.Small.Id != 0)
            {
                _fileToPeerMap[photo.Small.Id] = canonicalPeerId;
            }

            if (photo.Big != null && photo.Big.Id != 0)
            {
                _fileToPeerMap[photo.Big.Id] = canonicalPeerId;
            }
        }

        /// <summary>
        /// Registers all file IDs found within a user's profile photo.
        /// </summary>
        public static void RegisterProfilePhoto(ProfilePhoto? photo, long canonicalPeerId)
        {
            if (photo == null || canonicalPeerId == 0)
            {
                return;
            }

            if (photo.Small != null && photo.Small.Id != 0)
            {
                _fileToPeerMap[photo.Small.Id] = canonicalPeerId;
            }

            if (photo.Big != null && photo.Big.Id != 0)
            {
                _fileToPeerMap[photo.Big.Id] = canonicalPeerId;
            }
        }

        /// <summary>
        /// Extracts all TDLib file IDs embedded inside any MessageContent variant.
        /// </summary>
        public static List<int> ExtractFileIds(MessageContent? content)
        {
            var list = new List<int>();
            if (content == null)
            {
                return list;
            }

            switch (content)
            {
                case MessagePhoto photo:
                    if (photo.Photo?.Sizes != null)
                    {
                        foreach (var size in photo.Photo.Sizes)
                        {
                            if (size?.Photo != null && size.Photo.Id != 0)
                            {
                                list.Add(size.Photo.Id);
                            }
                        }
                    }
                    break;

                case MessageVideo video:
                    if (video.Video?.VideoValue != null && video.Video.VideoValue.Id != 0)
                    {
                        list.Add(video.Video.VideoValue.Id);
                    }
                    if (video.Video?.Thumbnail?.File != null && video.Video.Thumbnail.File.Id != 0)
                    {
                        list.Add(video.Video.Thumbnail.File.Id);
                    }
                    break;

                case MessageAnimation animation:
                    if (animation.Animation?.AnimationValue != null && animation.Animation.AnimationValue.Id != 0)
                    {
                        list.Add(animation.Animation.AnimationValue.Id);
                    }
                    if (animation.Animation?.Thumbnail?.File != null && animation.Animation.Thumbnail.File.Id != 0)
                    {
                        list.Add(animation.Animation.Thumbnail.File.Id);
                    }
                    break;

                case MessageAudio audio:
                    if (audio.Audio?.AudioValue != null && audio.Audio.AudioValue.Id != 0)
                    {
                        list.Add(audio.Audio.AudioValue.Id);
                    }
                    if (audio.Audio?.AlbumCoverThumbnail?.File != null && audio.Audio.AlbumCoverThumbnail.File.Id != 0)
                    {
                        list.Add(audio.Audio.AlbumCoverThumbnail.File.Id);
                    }
                    break;

                case MessageDocument doc:
                    if (doc.Document?.DocumentValue != null && doc.Document.DocumentValue.Id != 0)
                    {
                        list.Add(doc.Document.DocumentValue.Id);
                    }
                    if (doc.Document?.Thumbnail?.File != null && doc.Document.Thumbnail.File.Id != 0)
                    {
                        list.Add(doc.Document.Thumbnail.File.Id);
                    }
                    break;

                case MessageSticker sticker:
                    if (sticker.Sticker?.StickerValue != null && sticker.Sticker.StickerValue.Id != 0)
                    {
                        list.Add(sticker.Sticker.StickerValue.Id);
                    }
                    if (sticker.Sticker?.Thumbnail?.File != null && sticker.Sticker.Thumbnail.File.Id != 0)
                    {
                        list.Add(sticker.Sticker.Thumbnail.File.Id);
                    }
                    break;

                case MessageVoiceNote voice:
                    if (voice.VoiceNote?.Voice != null && voice.VoiceNote.Voice.Id != 0)
                    {
                        list.Add(voice.VoiceNote.Voice.Id);
                    }
                    break;

                case MessageVideoNote videoNote:
                    if (videoNote.VideoNote?.Video != null && videoNote.VideoNote.Video.Id != 0)
                    {
                        list.Add(videoNote.VideoNote.Video.Id);
                    }
                    if (videoNote.VideoNote?.Thumbnail?.File != null && videoNote.VideoNote.Thumbnail.File.Id != 0)
                    {
                        list.Add(videoNote.VideoNote.Thumbnail.File.Id);
                    }
                    break;
            }

            return list;
        }

        /// <summary>
        /// Clears all minithumbnail byte arrays from a message content object,
        /// preventing WinUI controls from decoding in-memory blurred previews of blocked content.
        /// </summary>
        public static void PurgeMinithumbnails(MessageContent? content)
        {
            if (content == null)
            {
                return;
            }

            switch (content)
            {
                case MessagePhoto photo:
                    if (photo.Photo != null)
                    {
                        photo.Photo.Minithumbnail = null;
                    }
                    break;

                case MessageVideo video:
                    if (video.Video != null)
                    {
                        video.Video.Minithumbnail = null;
                    }
                    break;

                case MessageAnimation animation:
                    if (animation.Animation != null)
                    {
                        animation.Animation.Minithumbnail = null;
                    }
                    break;

                case MessageDocument doc:
                    if (doc.Document != null)
                    {
                        doc.Document.Minithumbnail = null;
                    }
                    break;

                case MessageVideoNote videoNote:
                    if (videoNote.VideoNote != null)
                    {
                        videoNote.VideoNote.Minithumbnail = null;
                    }
                    break;
            }
        }
    }
}
