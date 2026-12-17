import { useEffect, useState } from 'react';
import { Alert, Avatar, Button, Modal, Space, Upload, message } from 'antd';
import { InboxOutlined } from '@ant-design/icons';
import type { UploadProps } from 'antd';
import * as authApi from '../api/auth';
import { extractErrorMessage } from '../api/errors';
import type { UserDto } from '../api/types';

const MAX_BYTES = 300 * 1024; // ~300 KB binary → base64 ≈ 400K chars (backend limit)

interface ProfilePictureModalProps {
  open: boolean;
  currentAvatar?: string | null;
  onClose: () => void;
  onSaved: (user: UserDto) => void;
}

/** Profil fotoğrafı seçici: dosyayı base64 data URL'e çevirip backend'e gönderir. */
export default function ProfilePictureModal({ open, currentAvatar, onClose, onSaved }: ProfilePictureModalProps) {
  const [preview, setPreview] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (open) {
      setPreview(null);
      setError(null);
    }
  }, [open]);

  const uploadProps: UploadProps = {
    accept: 'image/*',
    showUploadList: false,
    beforeUpload: (file) => {
      setError(null);
      if (!file.type.startsWith('image/')) {
        setError('Please choose an image file.');
        return false;
      }
      if (file.size > MAX_BYTES) {
        setError(`Image is too large (max ${Math.round(MAX_BYTES / 1024)} KB).`);
        return false;
      }
      const reader = new FileReader();
      reader.onload = () => setPreview(typeof reader.result === 'string' ? reader.result : null);
      reader.onerror = () => setError('Could not read the file.');
      reader.readAsDataURL(file);
      return false; // prevent antd's own upload — we send base64 ourselves
    },
  };

  const save = async (avatar: string | null) => {
    setSaving(true);
    try {
      const updated = await authApi.setAvatar(avatar);
      message.success(avatar ? 'Profile picture updated' : 'Profile picture removed');
      onSaved(updated);
      onClose();
    } catch (err) {
      setError(extractErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      title="Profile picture"
      open={open}
      onCancel={onClose}
      footer={null}
      destroyOnHidden
    >
      <Space direction="vertical" size="middle" style={{ width: '100%' }}>
        <div style={{ display: 'flex', justifyContent: 'center' }}>
          <Avatar src={preview ?? currentAvatar ?? undefined} size={96}>
            {!preview && !currentAvatar ? '?' : null}
          </Avatar>
        </div>

        {error && <Alert type="error" showIcon message={error} closable onClose={() => setError(null)} />}

        <Upload.Dragger {...uploadProps} style={{ textAlign: 'center' }}>
          <p className="ant-upload-drag-icon">
            <InboxOutlined />
          </p>
          <p className="ant-upload-text">Click or drag an image here</p>
          <p className="ant-upload-hint">PNG/JPG/WebP, max 300 KB — stored as base64 in the database.</p>
        </Upload.Dragger>

        <Space style={{ width: '100%', justifyContent: 'flex-end' }}>
          {currentAvatar && (
            <Button danger loading={saving} onClick={() => void save(null)}>
              Remove current picture
            </Button>
          )}
          <Button type="primary" disabled={!preview} loading={saving} onClick={() => void save(preview)}>
            Save
          </Button>
        </Space>
      </Space>
    </Modal>
  );
}